// Measures how fast the SOCKET gateway's line reader takes lines off a
// loopback TCP socket, against StreamReader.ReadLineAsync with no limit.
//
// Method: a client writes the whole input to a loopback socket and closes
// it in one write; the timed part is the reader draining every line from the server's
// end. Each case runs once to warm up, then five times; the median is
// printed. Run in Release on an otherwise idle machine:
//
//   dotnet run -c Release benchmarks/SocketLineRead.cs
#:project ../src/IviCli.Server/IviCli.Server.csproj
#:property TreatWarningsAsErrors=false
#:property PublishAot=false

using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using IviCli.Server.Socket;

var cases = new (string Name, int LineChars, int Lines)[]
{
    ("64-char lines", 64, 200_000),
    ("1024-byte lines", 1023, 20_000),
    ("1 Mi-char line", 1024 * 1024, 1),
    ("16 Mi-char line", SocketGatewayServer.MaxLineChars, 1),
};

foreach (var (name, lineChars, lines) in cases)
{
    var line = new byte[lineChars + 1];
    Array.Fill(line, (byte)'x');
    line[^1] = (byte)'\n';
    var mib = (double)line.Length * lines / (1024 * 1024);

    foreach (var reader in new[] { "StreamReader", "BoundedLineReader" })
    {
        await RunAsync(reader, line, lines);
        var times = new List<double>();
        for (var i = 0; i < 5; i++)
        {
            times.Add(await RunAsync(reader, line, lines));
        }
        times.Sort();
        var median = times[2];
        Console.WriteLine(
            $"{name, -16} {reader, -18} {median * 1000, 9:F1} ms  {mib / median, 8:F0} MiB/s  {median / lines * 1e6, 10:F2} us/line"
        );
    }
}

static async Task<double> RunAsync(string reader, byte[] line, int lines)
{
    using var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    var send = Task.Run(async () =>
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        var stream = client.GetStream();
        var all = new byte[line.Length * lines];
        for (var i = 0; i < lines; i++)
        {
            line.CopyTo(all, i * line.Length);
        }
        await stream.WriteAsync(all);
        client.Client.Shutdown(SocketShutdown.Send);
    });
    using var server = await listener.AcceptTcpClientAsync();
    using var text = new StreamReader(server.GetStream(), Encoding.UTF8);
    var bounded = new BoundedLineReader(server.GetStream(), SocketGatewayServer.MaxLineChars);
    var count = 0;
    var watch = Stopwatch.StartNew();
    while (
        (
            reader == "StreamReader"
                ? await text.ReadLineAsync()
                : await bounded.ReadLineAsync(default)
        )
            is not null
    )
    {
        count++;
    }
    watch.Stop();
    await send;
    if (count != lines)
    {
        throw new InvalidOperationException($"read {count} lines, expected {lines}");
    }
    return watch.Elapsed.TotalSeconds;
}
