using System.Net;
using System.Net.Sockets;
using IviCli.Application.Backends;
using IviCli.Backends.Vxi11;
using IviCli.Domain;
using IviCli.Domain.Devices;
using IviCli.Domain.Protocols;
using IviCli.Domain.Scpi;
using IviCli.Domain.Visa;
using IviCli.TestKit;
using Shouldly;
using static IviCli.Domain.Protocols.Vxi11Constants;

namespace IviCli.Backends.Vxi11.Tests;

/// <summary>
/// Unit tests for <see cref="Vxi11Backend"/> driving a hand-rolled stub
/// listener. The stub keeps the test focused on the client's RPC framing
/// and reply-decoding behaviour rather than reusing the real gateway —
/// that pairing is exercised by the end-to-end test in Task 3.
/// </summary>
public sealed class Vxi11BackendTests
{
    /// <summary>
    /// After Batch Q OpenAsync issues device_create_intr_chan +
    /// device_enable_srq right after create_link. Test stubs that don't
    /// drive SRQ semantics call this helper to drain + ack both RPCs.
    /// </summary>
    private static void AckInterruptSetup(StubSession session)
    {
        var createIntr = session.ReadCall();
        createIntr.Procedure.ShouldBe(ProcCreateIntrChan);
        session.WriteReply(createIntr.Xid, w => w.WriteInt32(Vxi11NoError));
        var enableSrq = session.ReadCall();
        enableSrq.Procedure.ShouldBe(ProcDeviceEnableSrq);
        session.WriteReply(enableSrq.Xid, w => w.WriteInt32(Vxi11NoError));
    }

    [Fact]
    public async Task OpenAsync_succeeds_when_stub_returns_no_error()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            // create_link
            var call = session.ReadCall();
            call.Procedure.ShouldBe(ProcCreateLink);
            session.WriteReply(call.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(42); // lid
                writer.WriteUInt32(0); // abort port
                writer.WriteUInt32(16 * 1024 * 1024); // maxRecvSize
            });
            AckInterruptSetup(session);
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();

        var result = await backend.OpenAsync(device, TestContext.Current.CancellationToken);

        result.ShouldBeOk();
        await stub.WaitForClientAsync();
    }

    [Theory]
    [InlineData("query")]
    [InlineData("read")]
    [InlineData("write")]
    [InlineData("trigger")]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task A_call_whose_reply_is_refused_for_its_size_leaves_a_close_that_returns_at_once(
        string operation
    )
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(7);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            AckInterruptSetup(session);

            if (operation == "query")
            {
                var write = session.ReadCall();
                session.WriteReply(write.Xid, writer =>
                {
                    writer.WriteInt32(Vxi11NoError);
                    writer.WriteUInt32(5);
                });
            }

            session.ReadCall();
            session.WriteMarker(16 * 1024 * 1024 + 4096 + 1);
            session.WaitForHangUp();
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        (await backend.OpenAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();

        var ct = TestContext.Current.CancellationToken;
        var failed = operation switch
        {
            "query" => (await backend.QueryAsync(device, ScpiQuery.From("*IDN?").ShouldBeOk(), ct))
                is Result<string, BackendError>.Error,
            "read" => (await backend.ReadAsync(device, ct)) is Result<string, BackendError>.Error,
            "trigger" => (await backend.TriggerAsync(device, ct))
                is Result<Unit, BackendError>.Error,
            _ => (await backend.WriteAsync(device, ScpiCommand.From("*RST").ShouldBeOk(), ct))
                is Result<Unit, BackendError>.Error,
        };

        failed.ShouldBeTrue();
        var closed = await backend
            .CloseAsync(device, TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        closed.ShouldBeOk();
    }

    [Fact]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task An_SRQ_setup_reply_refused_for_its_size_fails_the_open()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(7);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            session.ReadCall();
            session.WriteMarker(16 * 1024 * 1024 + 4096 + 1);
            session.WaitForHangUp();
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        var ct = TestContext.Current.CancellationToken;

        var opened = await backend.OpenAsync(device, ct);

        opened
            .ShouldBeError()
            .ShouldBeOfType<TransportDisconnected>()
            .Reason.ShouldContain("16781313");
        var closed = await backend.CloseAsync(device, ct).WaitAsync(TimeSpan.FromSeconds(5), ct);
        closed.ShouldBeOk();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task A_query_answer_is_taken_up_to_16_MiB_across_its_reads(int extra, bool taken)
    {
        const int Piece = 4 * 1024 * 1024;
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(7);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            AckInterruptSetup(session);

            var write = session.ReadCall();
            session.WriteReply(write.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteUInt32(5);
            });

            for (var i = 0; i < 4; i++)
            {
                var read = session.ReadCall();
                var last = i == 3 && extra == 0;
                session.WriteReply(read.Xid, writer =>
                {
                    writer.WriteInt32(Vxi11NoError);
                    writer.WriteInt32(last ? ReadReasonEnd : 0);
                    writer.WriteOpaque(new byte[Piece]);
                });
            }
            if (extra > 0)
            {
                var read = session.ReadCall();
                session.WriteReply(read.Xid, writer =>
                {
                    writer.WriteInt32(Vxi11NoError);
                    writer.WriteInt32(ReadReasonEnd);
                    writer.WriteOpaque(new byte[extra]);
                });
            }
            session.WaitForHangUp();
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        var ct = TestContext.Current.CancellationToken;
        (await backend.OpenAsync(device, ct)).ShouldBeOk();

        var result = await backend.QueryAsync(device, ScpiQuery.From("*IDN?").ShouldBeOk(), ct);

        if (taken)
        {
            result.ShouldBeOk().Length.ShouldBe(4 * Piece);
        }
        else
        {
            result
                .ShouldBeError()
                .ShouldBeOfType<TransportDisconnected>()
                .Reason.ShouldContain("16777217");
            (
                await backend.CloseAsync(device, ct).WaitAsync(TimeSpan.FromSeconds(5), ct)
            ).ShouldBeOk();
            return;
        }
        // The stub never answers the teardown calls; close only to release the socket.
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        try
        {
            await backend.CloseAsync(device, cts.Token).WaitAsync(TimeSpan.FromSeconds(5), ct);
        }
        catch (OperationCanceledException) { }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task A_teardown_reply_refused_for_its_size_leaves_the_close_returning_at_once(
        int answeredSteps
    )
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(7);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            AckInterruptSetup(session);

            if (answeredSteps > 0)
            {
                var disable = session.ReadCall();
                session.WriteReply(disable.Xid, w => w.WriteInt32(Vxi11NoError));
            }
            session.ReadCall();
            session.WriteMarker(16 * 1024 * 1024 + 4096 + 1);
            session.WaitForHangUp();
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        var ct = TestContext.Current.CancellationToken;
        (await backend.OpenAsync(device, ct)).ShouldBeOk();

        await backend.CloseAsync(device, ct).WaitAsync(TimeSpan.FromSeconds(5), ct);
    }

    [Fact]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task A_reply_split_into_fragments_fails_the_query_and_leaves_a_close_that_returns_at_once()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(7);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            AckInterruptSetup(session);

            var write = session.ReadCall();
            session.WriteReply(write.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteUInt32(5);
            });
            session.ReadCall();
            session.WriteMarker(8, lastFragment: false);
            session.WaitForHangUp();
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        var ct = TestContext.Current.CancellationToken;
        (await backend.OpenAsync(device, ct)).ShouldBeOk();

        var result = await backend.QueryAsync(device, ScpiQuery.From("*IDN?").ShouldBeOk(), ct);

        result.ShouldBeError().ShouldBeOfType<TransportDisconnected>();
        (await backend.CloseAsync(device, ct).WaitAsync(TimeSpan.FromSeconds(5), ct)).ShouldBeOk();
    }

    [Fact]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task A_device_error_on_a_write_keeps_the_session_for_the_next_call()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(7);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            AckInterruptSetup(session);

            var first = session.ReadCall();
            session.WriteReply(first.Xid, writer =>
            {
                writer.WriteInt32(Vxi11IoError);
                writer.WriteUInt32(0);
            });
            var second = session.ReadCall();
            session.WriteReply(second.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteUInt32(4);
            });
            session.WaitForHangUp();
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        var ct = TestContext.Current.CancellationToken;
        (await backend.OpenAsync(device, ct)).ShouldBeOk();

        (
            await backend.WriteAsync(device, ScpiCommand.From("*RST").ShouldBeOk(), ct)
        ).ShouldBeError();
        (await backend.WriteAsync(device, ScpiCommand.From("*CLS").ShouldBeOk(), ct)).ShouldBeOk();

        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        try
        {
            await backend.CloseAsync(device, cts.Token).WaitAsync(TimeSpan.FromSeconds(5), ct);
        }
        catch (OperationCanceledException) { }
    }

    [Fact]
    public async Task QueryAsync_writes_then_reads_and_returns_response_text()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(7);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            AckInterruptSetup(session);

            var write = session.ReadCall();
            write.Procedure.ShouldBe(ProcDeviceWrite);
            session.WriteReply(write.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteUInt32(8); // bytes accepted
            });

            var read = session.ReadCall();
            read.Procedure.ShouldBe(ProcDeviceRead);
            session.WriteReply(read.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(ReadReasonEnd);
                writer.WriteOpaque("FAKE,IDN\n"u8.ToArray());
            });
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        (await backend.OpenAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();

        var query = ScpiQuery.From("*IDN?").ShouldBeOk();
        var result = await backend.QueryAsync(device, query, TestContext.Current.CancellationToken);
        result.ShouldBeOk().ShouldBe("FAKE,IDN");

        await stub.WaitForClientAsync();
    }

    [Fact]
    public async Task WriteAsync_returns_failure_when_server_reports_error()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            var create = session.ReadCall();
            session.WriteReply(create.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(1);
                writer.WriteUInt32(0);
                writer.WriteUInt32(16 * 1024 * 1024);
            });
            AckInterruptSetup(session);
            var write = session.ReadCall();
            session.WriteReply(write.Xid, writer =>
            {
                writer.WriteInt32(Vxi11IoError);
                writer.WriteUInt32(0);
            });
        });

        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        (await backend.OpenAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();

        var command = ScpiCommand.From("OUTP ON").ShouldBeOk();
        var result = await backend.WriteAsync(
            device,
            command,
            TestContext.Current.CancellationToken
        );

        result.ShouldBeError().ShouldBeOfType<TransportDisconnected>();
    }

    [Fact]
    public async Task OpenAsync_returns_failure_for_non_inst_LanDevice()
    {
        var backend = new Vxi11Backend(12345);
        var device = new Device(
            DeviceName.From("d1").ShouldBeOk(),
            VisaResource.Parse("TCPIP0::127.0.0.1::hislip0::INSTR").ShouldBeOk(),
            Timeout.FromMilliseconds(1000).ShouldBeOk()
        );

        var result = await backend.OpenAsync(device, TestContext.Current.CancellationToken);

        result.ShouldBeError().ShouldBeOfType<TransportDisconnected>();
    }

    [Fact]
    [Spec(Standard.Vxi11, "B.5.4")]
    [Spec(Standard.Adr, "0053 §2")]
    public async Task Write_read_and_trigger_send_the_device_timeout_as_io_timeout_and_no_lock_timeout()
    {
        var ioTimeouts = new List<uint>();
        var lockTimeouts = new List<uint>();
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            AckCreateLink(session);
            AckInterruptSetup(session);
            var write = session.ReadCall();
            ioTimeouts.Add(write.Word(1)); // lid, io_timeout, lock_timeout, ...
            lockTimeouts.Add(write.Word(2));
            session.WriteReply(write.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteUInt32(6);
            });
            var read = session.ReadCall();
            ioTimeouts.Add(read.Word(2)); // lid, requestSize, io_timeout, lock_timeout, ...
            lockTimeouts.Add(read.Word(3));
            session.WriteReply(read.Xid, writer =>
            {
                writer.WriteInt32(Vxi11NoError);
                writer.WriteInt32(ReadReasonEnd);
                writer.WriteOpaque("1\n"u8.ToArray());
            });
            var trigger = session.ReadCall();
            trigger.Procedure.ShouldBe(ProcDeviceTrigger);
            ioTimeouts.Add(trigger.Word(3)); // lid, flags, lock_timeout, io_timeout
            lockTimeouts.Add(trigger.Word(2));
            session.WriteReply(trigger.Xid, writer => writer.WriteInt32(Vxi11NoError));
        });
        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice(timeoutMs: 1234);
        (await backend.OpenAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();

        (
            await backend.QueryAsync(
                device,
                ScpiQuery.From("*OPC?").ShouldBeOk(),
                TestContext.Current.CancellationToken
            )
        ).ShouldBeOk();
        (await backend.TriggerAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();

        await stub.WaitForClientAsync();
        ioTimeouts.ShouldBe([1234u, 1234u, 1234u]);
        lockTimeouts.ShouldBe([0u, 0u, 0u]);
    }

    [Fact]
    [Spec(Standard.Vxi11, "RULE B.6.27")]
    public async Task A_read_the_server_ends_with_error_15_is_a_timeout()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            AckCreateLink(session);
            AckInterruptSetup(session);
            var read = session.ReadCall();
            session.WriteReply(read.Xid, writer =>
            {
                writer.WriteInt32(Vxi11IoTimeout);
                writer.WriteInt32(0);
                writer.WriteOpaque([]);
            });
        });
        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        (await backend.OpenAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();

        var result = await backend.ReadAsync(device, TestContext.Current.CancellationToken);

        result.ShouldBeError().ShouldBeOfType<TransportTimeout>();
    }

    [Fact]
    [Spec(Standard.Vxi11, "RULE B.6.44")]
    public async Task A_trigger_the_server_ends_with_error_15_is_a_timeout()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            AckCreateLink(session);
            AckInterruptSetup(session);
            var trigger = session.ReadCall();
            session.WriteReply(trigger.Xid, writer => writer.WriteInt32(Vxi11IoTimeout));
        });
        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        (await backend.OpenAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();

        var result = await backend.TriggerAsync(device, TestContext.Current.CancellationToken);

        result.ShouldBeError().ShouldBeOfType<TransportTimeout>();
    }

    [Fact]
    [Spec(Standard.Adr, "0053 §3")]
    public async Task A_close_cut_short_still_releases_the_connection()
    {
        await using var stub = await StubServer.StartAsync(programmer: session =>
        {
            AckCreateLink(session);
            AckInterruptSetup(session);
            session.WaitForHangUp();
        });
        var backend = new Vxi11Backend(stub.Port);
        var device = BuildDevice();
        (await backend.OpenAsync(device, TestContext.Current.CancellationToken)).ShouldBeOk();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));

        try
        {
            await backend
                .CloseAsync(device, cts.Token)
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        }
        catch (OperationCanceledException) { }

        await stub.WaitForClientAsync()
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    private static void AckCreateLink(StubSession session)
    {
        var create = session.ReadCall();
        create.Procedure.ShouldBe(ProcCreateLink);
        session.WriteReply(create.Xid, writer =>
        {
            writer.WriteInt32(Vxi11NoError);
            writer.WriteInt32(1); // lid
            writer.WriteUInt32(0); // abort port
            writer.WriteUInt32(16 * 1024 * 1024); // maxRecvSize
        });
    }

    [Fact]
    [Spec(Standard.Vxi11, "RULE B.4.4")]
    [Spec(Standard.Adr, "0053 §2")]
    public void The_VXI11_backend_enforces_the_device_timeout_itself() =>
        new Vxi11Backend(12345).ShouldBeAssignableTo<IEnforcesDeviceTimeout>();

    [Fact]
    public async Task CloseAsync_is_noop_when_session_was_never_opened()
    {
        var backend = new Vxi11Backend(12345);
        var device = BuildDevice();

        var result = await backend.CloseAsync(device, TestContext.Current.CancellationToken);

        result.ShouldBeOk();
    }

    private static Device BuildDevice(int timeoutMs = 3000) =>
        new(
            DeviceName.From("dut").ShouldBeOk(),
            VisaResource.Parse("TCPIP0::127.0.0.1::inst0::INSTR").ShouldBeOk(),
            Timeout.FromMilliseconds(timeoutMs).ShouldBeOk()
        );

    private sealed class StubServer : IAsyncDisposable
    {
        private readonly TcpListener _listener;
        private readonly Task _runner;
        private readonly TaskCompletionSource _clientDone = new();

        private StubServer(TcpListener listener, Task runner)
        {
            _listener = listener;
            _runner = runner;
        }

        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public static Task<StubServer> StartAsync(Action<StubSession> programmer)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var tcs = new TaskCompletionSource<StubServer>();
            StubServer server = null!;
            var runner = Task.Run(async () =>
            {
                try
                {
                    var client = await listener.AcceptTcpClientAsync();
                    using var session = new StubSession(client);
                    programmer(session);
                    server.CompleteClient();
                }
                catch (Exception ex)
                {
                    server.FailClient(ex);
                }
            });
            server = new StubServer(listener, runner);
            tcs.SetResult(server);
            return tcs.Task;
        }

        public Task WaitForClientAsync() => _clientDone.Task;

        public ValueTask DisposeAsync()
        {
            _listener.Stop();
            return ValueTask.CompletedTask;
        }

        private void CompleteClient() => _clientDone.TrySetResult();

        private void FailClient(Exception ex) => _clientDone.TrySetException(ex);
    }

    private sealed class StubSession : IDisposable
    {
        private readonly TcpClient _client;
        private readonly NetworkStream _stream;

        public StubSession(TcpClient client)
        {
            _client = client;
            _stream = client.GetStream();
        }

        public StubCall ReadCall()
        {
            var bytes = Vxi11RecordFraming
                .ReadRecordAsync(_stream, default)
                .GetAwaiter()
                .GetResult();
            var reader = new Vxi11XdrCodec.XdrReader(bytes);
            var xid = reader.ReadUInt32();
            _ = reader.ReadUInt32(); // mtype = CALL
            _ = reader.ReadUInt32(); // rpcvers
            _ = reader.ReadUInt32(); // prog
            _ = reader.ReadUInt32(); // vers
            var proc = reader.ReadUInt32();
            _ = reader.ReadUInt32(); // cred flavor
            _ = reader.ReadOpaque(); // cred body
            _ = reader.ReadUInt32(); // verf flavor
            _ = reader.ReadOpaque(); // verf body
            return new StubCall(xid, proc, bytes.AsMemory(reader.Position));
        }

        /// <summary>Sends a last-fragment record marker announcing <paramref name="length"/> bytes, and no payload.</summary>
        public void WriteMarker(uint length, bool lastFragment = true)
        {
            var header = new byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(
                header,
                (lastFragment ? 0x80000000u : 0u) | length
            );
            _stream.Write(header);
        }

        /// <summary>
        /// Reads calls without answering them until the client closes the
        /// connection.
        /// </summary>
        public void WaitForHangUp()
        {
            try
            {
                while (true)
                {
                    _ = ReadCall();
                }
            }
            catch (Exception ex)
                when (ex is IOException or EndOfStreamException or InvalidDataException) { }
        }

        public void WriteReply(uint xid, Action<Vxi11XdrCodec.XdrWriter> body)
        {
            var writer = new Vxi11XdrCodec.XdrWriter();
            writer.WriteUInt32(xid);
            writer.WriteUInt32(1); // mtype = REPLY
            writer.WriteUInt32(MsgAccepted);
            writer.WriteUInt32(0); // verf flavor
            writer.WriteOpaque([]); // verf body
            writer.WriteUInt32(AcceptSuccess);
            body(writer);
            Vxi11RecordFraming
                .WriteRecordAsync(_stream, writer.ToArray(), default)
                .GetAwaiter()
                .GetResult();
        }

        public void Dispose()
        {
            _stream.Dispose();
            _client.Dispose();
        }
    }

    private readonly record struct StubCall(uint Xid, uint Procedure, ReadOnlyMemory<byte> Args)
    {
        /// <summary>The XDR word at <paramref name="index"/> of the call's arguments.</summary>
        public uint Word(int index) =>
            System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(
                Args.Span.Slice(index * 4, 4)
            );
    }
}
