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
