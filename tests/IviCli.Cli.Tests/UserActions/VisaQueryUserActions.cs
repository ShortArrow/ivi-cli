using IviCli.TestKit;
using Shouldly;

namespace IviCli.Cli.Tests.UserActions;

/// <summary>
/// The <c>visa query</c> rows of docs/user-behaviour.md, acted out with the
/// real <c>ivicli</c> against an instrument that <c>mock serve</c> serves.
/// </summary>
public sealed class VisaQueryUserActions : IDisposable
{
    private const string Idn = "ACME,DMM-1000,SN42,2.1";

    private readonly IvicliProcess _ivicli = new();

    public void Dispose() => _ivicli.Dispose();

    /// <summary>
    /// Given an instrument served on a free port and registered as
    /// <c>psu1</c>: the scenario answers <c>*IDN?</c>.
    /// </summary>
    private async Task GivenPsu1Answers()
    {
        (
            await _ivicli.RunAsync(
                "mock",
                "scenario",
                "create",
                "dmm",
                "--idn",
                Idn,
                "--initial",
                "idle"
            )
        ).ExitCode.ShouldBe(0);
        (
            await _ivicli.RunAsync(
                "mock",
                "rule",
                "add",
                "dmm",
                "--in",
                "idle",
                "--match",
                "*IDN?",
                "--respond",
                Idn
            )
        ).ExitCode.ShouldBe(0);
        var port = LoopbackGateway.FreePort();
        await _ivicli.StartAsync(
            "connect:",
            "mock",
            "serve",
            "dmm",
            "--type",
            "socket",
            "--port",
            $"{port}",
            "--alias",
            "served"
        );
        (
            await _ivicli.RunAsync("visa", "add", "psu1", $"TCPIP::127.0.0.1::{port}::SOCKET")
        ).ExitCode.ShouldBe(0);
    }

    [Fact]
    [Trait("UserAction", "VI-query-01")]
    public async Task An_explicit_alias_prints_the_response_and_exits_zero()
    {
        await GivenPsu1Answers();

        var outcome = await _ivicli.RunAsync("visa", "query", "psu1", "*IDN?");

        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
        outcome.Stdout.TrimEnd().ShouldBe(Idn);
    }

    [Fact]
    [Trait("UserAction", "VI-query-02")]
    public async Task The_current_device_answers_a_query_with_no_alias()
    {
        await GivenPsu1Answers();
        (await _ivicli.RunAsync("visa", "use", "psu1")).ExitCode.ShouldBe(0);

        var outcome = await _ivicli.RunAsync("visa", "query", "*IDN?");

        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
        outcome.Stdout.TrimEnd().ShouldBe(Idn);
    }
}
