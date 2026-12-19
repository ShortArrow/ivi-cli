using System.CommandLine;
using IviCli.Cli.Commands;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace IviCli.Cli.Tests.Commands;

public sealed class RootCommandTests
{
    [Fact]
    public async Task No_arguments_print_help_to_stdout_and_exit_zero()
    {
        var (exitCode, stdout, stderr) = await Invoke([]);

        exitCode.ShouldBe(0);
        stdout.ShouldContain("Usage:");
        stdout.ShouldContain("visa");
        stderr.ShouldBeEmpty();
    }

    [Fact]
    public async Task An_unknown_subcommand_still_fails()
    {
        var (exitCode, _, stderr) = await Invoke(["no-such-command"]);

        exitCode.ShouldNotBe(0);
        stderr.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task Help_prints_usage_and_exits_zero()
    {
        var (exitCode, stdout, _) = await Invoke(["--help"]);

        exitCode.ShouldBe(0);
        stdout.ShouldContain("Usage:");
    }

    [Fact]
    public async Task Version_exits_zero()
    {
        var (exitCode, stdout, _) = await Invoke(["--version"]);

        exitCode.ShouldBe(0);
        stdout.ShouldNotBeEmpty();
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> Invoke(string[] args)
    {
        var root = CommandTree.Build(new ServiceCollection().BuildServiceProvider());
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exitCode = await root.Parse(args)
            .InvokeAsync(
                new InvocationConfiguration { Output = stdout, Error = stderr },
                CancellationToken.None
            );
        return (exitCode, stdout.ToString(), stderr.ToString());
    }
}
