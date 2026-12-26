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
using Microsoft.Extensions.Logging;
using Shouldly;

namespace IviCli.Server.Tests;

/// <summary>
/// The sub-address a client sends in Initialize reaches the log and the
/// FatalError text with its control characters escaped, so a client
/// cannot start a forged line in either.
/// </summary>
public sealed class HiSlipSubAddressEscapeTests
{
    [Fact]
    public async Task An_unrouted_sub_address_with_a_line_break_is_escaped_in_the_log_and_the_FatalError()
    {
        var port = LoopbackGateway.FreePort();
        var serverName = ServerName.From("hislip-srv").ShouldBeOk();
        var server = new IviCli.Domain.Servers.Server(
            serverName,
            ServerType.HiSlip,
            IpAddress.From("127.0.0.1").ShouldBeOk(),
            Port.From(port).ShouldBeOk()
        );
        var config = ConfigDocument.Empty.AddServer(server).ShouldBeOk();
        var logger = new MessageLogger();
        var gateway = new HiSlipGatewayServer(new FakeBackendFactory(new FakeBackend()), logger);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        (port, var run) = LoopbackGateway.Start(server, s =>
            gateway.RunAsync(s, config, cts.Token)
        );

        using var client = await ConnectAsync(port, cts.Token);
        var stream = client.GetStream();
        var subAddress = Encoding.ASCII.GetBytes("x\nFORGED");
        var header = new byte[HiSlipMessage.HeaderSize];
        HiSlipMessage.WriteHeader(
            header,
            HiSlipMessageType.Initialize,
            0,
            0x01000000,
            (ulong)subAddress.Length
        );
        await stream.WriteAsync(header, cts.Token);
        await stream.WriteAsync(subAddress, cts.Token);

        await stream.ReadExactlyAsync(header, cts.Token);
        var reply = HiSlipMessage.ReadHeader(header);
        var text = new byte[reply.PayloadLength];
        await stream.ReadExactlyAsync(text, cts.Token);
        await cts.CancelAsync();
        try
        {
            await run;
        }
        catch (OperationCanceledException) { }

        reply.Type.ShouldBe(HiSlipMessageType.FatalError);
        Encoding.ASCII.GetString(text).ShouldNotContain('\n');
        logger.Messages.ShouldContain(m => m.Contains("FORGED", StringComparison.Ordinal));
        logger.Messages.ShouldAllBe(m => !m.Contains('\n'));
    }

    private static async Task<TcpClient> ConnectAsync(int port, CancellationToken ct)
    {
        for (var i = 0; ; i++)
        {
            var client = new TcpClient();
            try
            {
                await client.ConnectAsync(IPAddress.Loopback, port, ct);
                return client;
            }
            catch (SocketException) when (i < 50)
            {
                client.Dispose();
                await Task.Delay(50, ct);
            }
        }
    }

    private sealed class MessageLogger : ILogger<HiSlipGatewayServer>
    {
        private readonly List<string> _messages = [];

        public IReadOnlyList<string> Messages
        {
            get
            {
                lock (_messages)
                {
                    return [.. _messages];
                }
            }
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter
        )
        {
            lock (_messages)
            {
                _messages.Add(formatter(state, exception));
            }
        }
    }
}
