using System.Net;
using System.Net.Sockets;
using IviCli.Api.Authentication;
using IviCli.Application.Auth;
using IviCli.Application.Configuration;
using IviCli.Application.Servers;
using IviCli.Cli.Commands;
using IviCli.Domain.Servers;
using IviCli.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>
/// <c>api stop</c> finds the listener through one record. The record belongs
/// to the listener that is serving.
/// </summary>
[Collection(ConsoleRedirection.Name)]
public sealed class ApiStartRecordTests
{
    private const int OtherProcessId = 4242;

    [Fact]
    public async Task A_start_whose_port_is_taken_leaves_the_running_listeners_record()
    {
        using var running = new TcpListener(IPAddress.Loopback, 0);
        running.Start();
        var registry = new FakeServerProcessRegistry();
        await Record(registry);

        var exitCode = await Start(registry, PortOf(running), CancellationToken.None);

        exitCode.ShouldNotBe(ExitCodeMapper.Success);
        (await RecordedProcessId(registry)).ShouldBe(OtherProcessId);
    }

    [Fact]
    public async Task A_listener_that_ends_leaves_the_record_another_one_wrote()
    {
        var registry = new FakeServerProcessRegistry();
        using var stop = new CancellationTokenSource();

        var serving = Start(registry, FreePort(), stop.Token);
        await UntilRecorded(registry, Environment.ProcessId, serving);
        await Record(registry);
        await stop.CancelAsync();
        await serving;

        (await RecordedProcessId(registry)).ShouldBe(OtherProcessId);
    }

    [Fact]
    public async Task A_listener_that_ends_removes_its_own_record()
    {
        var registry = new FakeServerProcessRegistry();
        using var stop = new CancellationTokenSource();

        var serving = Start(registry, FreePort(), stop.Token);
        await UntilRecorded(registry, Environment.ProcessId, serving);
        await stop.CancelAsync();

        (await serving).ShouldBe(ExitCodeMapper.Success);
        (await RecordedProcessId(registry)).ShouldBeNull();
    }

    private static async Task Record(FakeServerProcessRegistry registry) =>
        await registry.WriteAsync(
            ServerName.ManagementApi,
            OtherProcessId,
            DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken
        );

    private static async Task<int?> RecordedProcessId(FakeServerProcessRegistry registry) =>
        (await registry.ReadAsync(ServerName.ManagementApi, TestContext.Current.CancellationToken))
            .ShouldBeOk()
            ?.ProcessId;

    private static async Task UntilRecorded(
        FakeServerProcessRegistry registry,
        int processId,
        Task serving
    )
    {
        while (await RecordedProcessId(registry) != processId)
        {
            serving.IsCompleted.ShouldBeFalse();
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    private static int PortOf(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return PortOf(probe);
    }

    private static async Task<int> Start(
        FakeServerProcessRegistry registry,
        int port,
        CancellationToken stop
    )
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfigStore>(new FakeConfigStore())
            .AddSingleton<IApiTokenStore>(new FakeApiTokenStore())
            .AddSingleton(new ApiAuthenticationOptions())
            .AddSingleton<IServerProcessRegistry>(registry)
            .BuildServiceProvider();
        var originalError = Console.Error;
        Console.SetError(TextWriter.Null);
        try
        {
            return await ApiCommand
                .Build(services)
                .Parse(["start", "--port", $"{port}"])
                .InvokeAsync(cancellationToken: stop);
        }
        finally
        {
            Console.SetError(originalError);
        }
    }
}
