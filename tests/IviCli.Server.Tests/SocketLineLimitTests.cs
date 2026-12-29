using System.Net;
using System.Net.Sockets;
using System.Text;
using IviCli.Server.Socket;
using Microsoft.Extensions.Logging;
using Shouldly;
using Xunit;

namespace IviCli.Server.Tests;

/// <summary>
/// A client's line must not grow the SOCKET gateway's memory past
/// 16 Mi characters; a longer one ends that
/// client's connection and no other.
/// </summary>
public sealed class SocketLineLimitTests
{
    private const int Max = 16 * 1024 * 1024;

    [Fact]
    public async Task A_line_at_the_maximum_leaves_the_connection_answering()
    {
        await using var harness = await SocketGatewayHarness.StartAsync();
        using var client = await ConnectAsync(harness);
        var stream = client.GetStream();

        await stream.WriteAsync(Line(Max), harness.Token);
        await stream.WriteAsync("*IDN?\n"u8.ToArray(), harness.Token);

        (await ReadLineAsync(stream, harness.Token)).ShouldBe("FAKE,SOCKET,0,1.0");
    }

    [Fact]
    public async Task A_line_over_the_maximum_ends_that_connection_only()
    {
        await using var harness = await SocketGatewayHarness.StartAsync();
        using var other = await ConnectAsync(harness);
        var otherStream = other.GetStream();
        using var client = await ConnectAsync(harness);
        var stream = client.GetStream();

        var over = new byte[Max + 1];
        Array.Fill(over, (byte)'x');
        await stream.WriteAsync(over, harness.Token);

        (await stream.ReadAsync(new byte[1], harness.Token)).ShouldBe(0);
        harness.Logger.Entries.ShouldContain(e =>
            e.Level == LogLevel.Warning && e.Message.Contains("line exceeds the maximum")
        );
        await otherStream.WriteAsync("*IDN?\n"u8.ToArray(), harness.Token);
        (await ReadLineAsync(otherStream, harness.Token)).ShouldBe("FAKE,SOCKET,0,1.0");
    }

    private static byte[] Line(int chars)
    {
        var bytes = new byte[chars + 1];
        Array.Fill(bytes, (byte)' ');
        bytes[^1] = (byte)'\n';
        return bytes;
    }

    private static async Task<TcpClient> ConnectAsync(SocketGatewayHarness harness)
    {
        var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, harness.ListenPort, harness.Token);
        return client;
    }

    private static async Task<string> ReadLineAsync(NetworkStream stream, CancellationToken ct)
    {
        var text = new StringBuilder();
        var one = new byte[1];
        while (await stream.ReadAsync(one, ct) == 1 && one[0] != '\n')
        {
            text.Append((char)one[0]);
        }
        return text.ToString();
    }
}
