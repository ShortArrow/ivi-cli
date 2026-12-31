using System.Net;
using System.Net.Sockets;
using System.Text;
using IviCli.Backends.Fake;
using IviCli.Domain;
using IviCli.Domain.Configuration;
using IviCli.Domain.Devices;
using IviCli.Domain.Protocols;
using IviCli.Domain.Servers;
using IviCli.Domain.Visa;
using IviCli.Server.HiSlip;
using IviCli.TestKit;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace IviCli.Server.Tests;

/// <summary>
/// A client's length fields must not size the gateway's allocations
/// beyond the maximum message size it advertises.
/// </summary>
public sealed class HiSlipPayloadLimitTests
{
    private const ulong Max = HiSlipGatewayServer.DefaultMaxMessageSize;

    [Fact]
    public async Task An_Initialize_payload_over_the_maximum_gets_a_FatalError()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = client.GetStream();

        await SendHeaderAsync(stream, HiSlipMessageType.Initialize, 0x01000000, Max + 1);

        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.FatalError);
    }

    [Fact]
    public async Task Data_over_the_maximum_without_DataEnd_gets_a_FatalError()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = client.GetStream();
        var subAddress = Encoding.ASCII.GetBytes("hislip0");
        await SendHeaderAsync(
            stream,
            HiSlipMessageType.Initialize,
            0x01000000,
            (ulong)subAddress.Length
        );
        await stream.WriteAsync(subAddress, gateway.Token);
        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.InitializeResponse);

        var chunk = new byte[(int)(Max / 2) + 1];
        Array.Fill(chunk, (byte)'A');
        await SendHeaderAsync(stream, HiSlipMessageType.Data, 0, (ulong)chunk.Length);
        await stream.WriteAsync(chunk, gateway.Token);
        await SendHeaderAsync(stream, HiSlipMessageType.Data, 1, (ulong)chunk.Length);
        await stream.WriteAsync(chunk, gateway.Token);

        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.FatalError);
    }

    [Fact]
    public async Task Data_fragments_that_sum_to_exactly_the_maximum_pass_the_size_check()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);
        var query = Encoding.ASCII.GetBytes("*IDN?\n");
        var pad = Spaces((int)Max - query.Length);

        await SendAsync(stream, HiSlipMessageType.Data, 0, pad);
        await SendAsync(stream, HiSlipMessageType.DataEnd, 1, query);

        (await ReadReplyTextAsync(stream)).ShouldNotContain("maximum message size");
    }

    [Fact]
    public async Task A_single_DataEnd_of_exactly_the_maximum_passes_the_size_check()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);
        var message = Spaces((int)Max);
        "*IDN?\n"u8.CopyTo(message.AsSpan(message.Length - 6));

        await SendAsync(stream, HiSlipMessageType.DataEnd, 0, message);

        (await ReadReplyTextAsync(stream)).ShouldNotContain("maximum message size");
    }

    [Fact]
    public async Task A_single_DataEnd_one_byte_over_the_maximum_gets_a_FatalError()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);

        await SendHeaderAsync(stream, HiSlipMessageType.DataEnd, 0, Max + 1);

        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.FatalError);
    }

    [Fact]
    public async Task Data_fragments_one_byte_over_the_maximum_get_a_FatalError()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);

        await SendAsync(stream, HiSlipMessageType.Data, 0, Spaces((int)Max));
        await SendAsync(stream, HiSlipMessageType.DataEnd, 1, "\n"u8.ToArray());

        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.FatalError);
    }

    [Fact]
    public async Task A_length_of_ulong_max_gets_a_FatalError()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);
        await SendAsync(stream, HiSlipMessageType.Data, 0, Spaces(16));

        await SendHeaderAsync(stream, HiSlipMessageType.DataEnd, 1, ulong.MaxValue);

        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.FatalError);
    }

    [Fact]
    public async Task An_AsyncInitialize_payload_over_the_maximum_gets_a_FatalError()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = client.GetStream();

        await SendHeaderAsync(stream, HiSlipMessageType.AsyncInitialize, 0, Max + 1);

        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.FatalError);
    }

    [Fact]
    public async Task An_async_channel_message_over_the_maximum_gets_a_FatalError()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = client.GetStream();
        await SendHeaderAsync(stream, HiSlipMessageType.AsyncInitialize, 0, 0);
        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.AsyncInitializeResponse);

        await SendHeaderAsync(stream, HiSlipMessageType.AsyncLock, 0, Max + 1);

        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.FatalError);
    }

    [Fact]
    public async Task A_zero_length_DataEnd_leaves_the_session_answering()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);

        await SendHeaderAsync(stream, HiSlipMessageType.DataEnd, 0, 0);
        await SendAsync(stream, HiSlipMessageType.DataEnd, 1, "*IDN?\n"u8.ToArray());

        var reply = await ReadHeaderAsync(stream);
        reply.Type.ShouldBe(HiSlipMessageType.DataEnd);
    }

    [Fact]
    public async Task A_single_message_over_the_maximum_ends_the_connection()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);

        await SendHeaderAsync(stream, HiSlipMessageType.DataEnd, 0, Max + 1);

        await ShouldGetFatalErrorThenEndOfStreamAsync(stream);
    }

    [Fact]
    public async Task Data_fragments_over_the_maximum_end_the_connection()
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);

        await SendAsync(stream, HiSlipMessageType.Data, 0, Spaces((int)Max));
        await SendAsync(stream, HiSlipMessageType.DataEnd, 1, "\n"u8.ToArray());

        await ShouldGetFatalErrorThenEndOfStreamAsync(stream);
    }

    [Theory]
    [InlineData(ulong.MaxValue)]
    [InlineData(2UL * 1024 * 1024 * 1024)]
    public async Task A_huge_length_is_refused_before_any_payload_byte_is_sent(ulong length)
    {
        await using var gateway = await Gateway.StartAsync();
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);

        await SendHeaderAsync(stream, HiSlipMessageType.DataEnd, 0, length);

        await ShouldGetFatalErrorThenEndOfStreamAsync(stream);
    }

    [Fact]
    public async Task Another_client_keeps_answering_after_one_is_cut()
    {
        await using var gateway = await Gateway.StartAsync();
        using var other = await gateway.ConnectAsync();
        var otherStream = await InitializeAsync(gateway, other);
        using var client = await gateway.ConnectAsync();
        var stream = await InitializeAsync(gateway, client);

        await SendHeaderAsync(stream, HiSlipMessageType.DataEnd, 0, Max + 1);
        await ShouldGetFatalErrorThenEndOfStreamAsync(stream);

        await SendAsync(otherStream, HiSlipMessageType.DataEnd, 0, "*IDN?\n"u8.ToArray());
        (await ReadHeaderAsync(otherStream)).Type.ShouldBe(HiSlipMessageType.DataEnd);
    }

    /// <summary>
    /// Reads the FatalError and its reason, then expects the gateway to
    /// close the stream: a read returning no bytes, not a timeout.
    /// </summary>
    private static async Task ShouldGetFatalErrorThenEndOfStreamAsync(NetworkStream stream)
    {
        var header = await ReadHeaderAsync(stream);
        header.Type.ShouldBe(HiSlipMessageType.FatalError);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await stream.ReadExactlyAsync(new byte[header.PayloadLength], cts.Token);
        (await stream.ReadAsync(new byte[1], cts.Token)).ShouldBe(0);
    }

    /// <summary>
    /// Reads the next message's payload as text. A message at the limit is
    /// still refused by the SCPI layer as too long a command, so the
    /// size check is told apart by the FatalError's reason.
    /// </summary>
    private static async Task<string> ReadReplyTextAsync(NetworkStream stream)
    {
        var header = await ReadHeaderAsync(stream);
        var payload = new byte[header.PayloadLength];
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await stream.ReadExactlyAsync(payload, cts.Token);
        return Encoding.ASCII.GetString(payload);
    }

    private static byte[] Spaces(int length)
    {
        var bytes = new byte[length];
        Array.Fill(bytes, (byte)' ');
        return bytes;
    }

    private static async Task<NetworkStream> InitializeAsync(Gateway gateway, TcpClient client)
    {
        var stream = client.GetStream();
        var subAddress = Encoding.ASCII.GetBytes("hislip0");
        await SendHeaderAsync(
            stream,
            HiSlipMessageType.Initialize,
            0x01000000,
            (ulong)subAddress.Length
        );
        await stream.WriteAsync(subAddress, gateway.Token);
        (await ReadHeaderAsync(stream)).Type.ShouldBe(HiSlipMessageType.InitializeResponse);
        return stream;
    }

    private static async Task SendAsync(
        NetworkStream stream,
        HiSlipMessageType type,
        uint parameter,
        byte[] payload
    )
    {
        await SendHeaderAsync(stream, type, parameter, (ulong)payload.Length);
        await stream.WriteAsync(payload);
    }

    private static async Task SendHeaderAsync(
        NetworkStream stream,
        HiSlipMessageType type,
        uint parameter,
        ulong length
    )
    {
        var header = new byte[HiSlipMessage.HeaderSize];
        HiSlipMessage.WriteHeader(header, type, 0, parameter, length);
        await stream.WriteAsync(header);
    }

    private static async Task<HiSlipHeader> ReadHeaderAsync(NetworkStream stream)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var header = new byte[HiSlipMessage.HeaderSize];
        await stream.ReadExactlyAsync(header, cts.Token);
        return HiSlipMessage.ReadHeader(header);
    }

    private sealed class Gateway : IAsyncDisposable
    {
        private readonly CancellationTokenSource _cts = new(TimeSpan.FromSeconds(30));
        private Task _run = Task.CompletedTask;
        private int _port;

        public CancellationToken Token => _cts.Token;

        public static async Task<Gateway> StartAsync()
        {
            var gateway = new Gateway();
            var port = LoopbackGateway.FreePort();
            var deviceName = DeviceName.From("dut").ShouldBeOk();
            var serverName = ServerName.From("hislip-srv").ShouldBeOk();
            var server = new IviCli.Domain.Servers.Server(
                serverName,
                ServerType.HiSlip,
                IpAddress.From("127.0.0.1").ShouldBeOk(),
                Port.From(port).ShouldBeOk()
            );
            var config = ConfigDocument
                .Empty.AddDevice(
                    new Device(
                        deviceName,
                        VisaResource.Parse("TCPIP0::127.0.0.1::hislip0::INSTR").ShouldBeOk(),
                        Timeout.FromMilliseconds(3000).ShouldBeOk()
                    )
                )
                .ShouldBeOk()
                .AddServer(server)
                .ShouldBeOk()
                .AddRoute(
                    new Route(serverName, PublicEndpoint.From("hislip0").ShouldBeOk(), deviceName)
                )
                .ShouldBeOk();
            var hislip = new HiSlipGatewayServer(
                new FakeBackendFactory(new FakeBackend()),
                NullLogger<HiSlipGatewayServer>.Instance
            );
            (gateway._port, gateway._run) = LoopbackGateway.Start(server, s =>
                hislip.RunAsync(s, config, gateway._cts.Token)
            );
            return gateway;
        }

        public async Task<TcpClient> ConnectAsync()
        {
            for (var i = 0; ; i++)
            {
                var client = new TcpClient();
                try
                {
                    await client.ConnectAsync(IPAddress.Loopback, _port, _cts.Token);
                    return client;
                }
                catch (SocketException) when (i < 50)
                {
                    client.Dispose();
                    await Task.Delay(50, _cts.Token);
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            await _cts.CancelAsync();
            try
            {
                await _run;
            }
            catch (OperationCanceledException) { }
            _cts.Dispose();
        }
    }
}
