using Shouldly;

namespace IviCli.Cli.Tests.UserActions;

/// <summary>
/// The <c>mock scenario remove</c> rows of docs/user-behaviour.md, acted out
/// with the real <c>ivicli</c>.
/// </summary>
public sealed class MockScenarioRemoveUserActions : IDisposable
{
    private const string Idn = "ACME,DMM-1000,SN42,2.1";

    private readonly IvicliProcess _ivicli = new();

    public void Dispose() => _ivicli.Dispose();

    /// <summary>
    /// Pins what <c>ivicli</c> does today, which is not what the row expects.
    /// When this fails because the removal is refused, assert the row's Then
    /// here instead and set its Differs to <c>no</c>.
    /// </summary>
    [Fact]
    [Trait("UserAction", "MK-sremove-05")]
    public async Task Today_a_scenario_in_use_is_removed_and_its_device_loses_the_mock()
    {
        await Succeed("mock", "scenario", "create", "demo", "--idn", Idn, "--initial", "idle");
        await Succeed(
            "mock",
            "rule",
            "add",
            "demo",
            "--in",
            "idle",
            "--match",
            "*IDN?",
            "--respond",
            Idn
        );
        await Succeed("visa", "add", "psu1", "TCPIP::127.0.0.1::1::SOCKET");
        await Succeed("mock", "scenario", "activate", "demo", "--for", "psu1");
        (await Succeed("visa", "query", "psu1", "*IDN?")).Stdout.TrimEnd().ShouldBe(Idn);

        var removal = await Succeed("mock", "scenario", "remove", "demo");

        removal.Stdout.TrimEnd().ShouldBe("removed scenario demo");
        removal.Stderr.ShouldBeEmpty();
        (await _ivicli.RunAsync("mock", "scenario", "show", "demo")).Stderr.ShouldContain(
            "scenario 'demo' not found"
        );
        (await _ivicli.RunAsync("visa", "query", "psu1", "*IDN?")).ExitCode.ShouldNotBe(0);
    }

    private async Task<IvicliProcess.Outcome> Succeed(params string[] args)
    {
        var outcome = await _ivicli.RunAsync(args);
        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
        return outcome;
    }
}
