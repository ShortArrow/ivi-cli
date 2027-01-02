using IviCli.Application.Configuration;
using IviCli.Application.Servers;
using IviCli.Cli.Commands;
using IviCli.Domain.Configuration;
using IviCli.Domain.Servers;
using IviCli.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>
/// <c>api stop</c> and <c>server stop</c> end the process that wrote the
/// record. The system can give its id to another program once it has ended;
/// that program started after the record was written and is left alone.
/// </summary>
[Collection(ConsoleRedirection.Name)]
public sealed class StopCommandProcessIdentityTests
{
    private static readonly ServerName Gateway = ServerName.From("gw").ShouldBeOk();

    [Theory]
    [InlineData("api")]
    [InlineData("server")]
    public async Task A_program_that_started_after_the_record_is_left_alone(string command)
    {
        using var other = new IdleProcess();
        var registry = new FakeServerProcessRegistry();

        var (exitCode, output) = await Stop(
            command,
            registry,
            other.Id,
            other.StartedAt - TimeSpan.FromHours(1)
        );

        other.HasEnded(TimeSpan.FromMilliseconds(300)).ShouldBeFalse();
        exitCode.ShouldBe(ExitCodeMapper.Success);
        output.ShouldContain("not running");
        (await registry.ListAsync(TestContext.Current.CancellationToken))
            .ShouldBeOk()
            .ShouldBeEmpty();
    }

    [Theory]
    [InlineData("api")]
    [InlineData("server")]
    public async Task The_process_that_wrote_the_record_is_ended(string command)
    {
        using var server = new IdleProcess();
        var registry = new FakeServerProcessRegistry();

        var (exitCode, output) = await Stop(
            command,
            registry,
            server.Id,
            server.StartedAt + TimeSpan.FromSeconds(1)
        );

        server.HasEnded(TimeSpan.FromSeconds(5)).ShouldBeTrue();
        exitCode.ShouldBe(ExitCodeMapper.Success);
        output.ShouldContain("stopped");
        (await registry.ListAsync(TestContext.Current.CancellationToken))
            .ShouldBeOk()
            .ShouldBeEmpty();
    }

    private static async Task<(int ExitCode, string Output)> Stop(
        string command,
        FakeServerProcessRegistry registry,
        int processId,
        DateTimeOffset recordedAt
    )
    {
        var ct = TestContext.Current.CancellationToken;
        var isApi = command == "api";
        await registry.WriteAsync(
            isApi ? ServerName.ManagementApi : Gateway,
            processId,
            recordedAt,
            ct
        );
        var config = ConfigDocument
            .Empty.AddServer(
                new Domain.Servers.Server(
                    Gateway,
                    ServerType.Socket,
                    IpAddress.From("127.0.0.1").ShouldBeOk(),
                    Port.From(5025).ShouldBeOk()
                )
            )
            .ShouldBeOk();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfigStore>(new FakeConfigStore(config))
            .AddSingleton<IServerProcessRegistry>(registry)
            .AddSingleton<StopServerCommandHandler>()
            .BuildServiceProvider();
        var output = new StringWriter();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(output);
        Console.SetError(output);
        try
        {
            var root = isApi ? ApiCommand.Build(services) : ServerLifecycleCommand.Build(services);
            string[] args = isApi ? ["stop"] : ["stop", Gateway.Value];
            var exitCode = await root.Parse(args).InvokeAsync(cancellationToken: ct);
            return (exitCode, output.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
}
