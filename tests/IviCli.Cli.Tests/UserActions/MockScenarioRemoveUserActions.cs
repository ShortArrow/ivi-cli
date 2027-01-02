using System.Net;
using System.Net.Sockets;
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

    [Fact]
    [Trait("UserAction", "MK-sremove-05")]
    public async Task A_scenario_in_use_is_kept_and_the_device_stays_simulated()
    {
        using var instrument = new TcpListener(IPAddress.Loopback, 0);
        instrument.Start();
        var port = ((IPEndPoint)instrument.LocalEndpoint).Port;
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
        await Succeed("visa", "add", "psu1", $"TCPIP::127.0.0.1::{port}::SOCKET");
        await Succeed("mock", "scenario", "activate", "demo", "--for", "psu1");
        (await Succeed("visa", "query", "psu1", "*IDN?")).Stdout.TrimEnd().ShouldBe(Idn);
        instrument.Pending().ShouldBeFalse();

        var removal = await _ivicli.RunAsync("mock", "scenario", "remove", "demo");

        removal.ExitCode.ShouldNotBe(0);
        removal.Stderr.ShouldContain("psu1");
        removal.Stderr.ShouldContain($"TCPIP0::127.0.0.1::{port}::SOCKET");
        removal.Stderr.ShouldContain("ivicli mock scenario deactivate --for psu1");
        (await Succeed("visa", "query", "psu1", "*IDN?")).Stdout.TrimEnd().ShouldBe(Idn);
        instrument.Pending().ShouldBeFalse();
    }

    [Fact]
    [Trait("UserAction", "MK-sremove-06")]
    public async Task A_scenario_mock_serve_uses_is_kept_and_the_unserve_command_is_named()
    {
        await Succeed("mock", "scenario", "create", "demo", "--idn", Idn, "--initial", "idle");
        await _ivicli.StartAsync(
            "listening on",
            "mock",
            "serve",
            "demo",
            "--type",
            "socket",
            "--port",
            FreePort()
        );

        var removal = await _ivicli.RunAsync("mock", "scenario", "remove", "demo");

        removal.ExitCode.ShouldNotBe(0);
        removal.Stderr.ShouldContain("ivicli mock unserve mock-socket-");
        await Succeed("mock", "scenario", "show", "demo");
    }

    [Fact]
    [Trait("UserAction", "MK-sremove-10")]
    public async Task A_scenario_is_kept_when_the_session_cannot_say_whether_it_is_in_use()
    {
        await Succeed("mock", "scenario", "create", "demo", "--idn", Idn, "--initial", "idle");
        await File.WriteAllTextAsync(
            _ivicli.SessionFile,
            "{broken",
            TestContext.Current.CancellationToken
        );

        var removal = await _ivicli.RunAsync("mock", "scenario", "remove", "demo");

        removal.ExitCode.ShouldBe(4, removal.Stderr);
        removal.Stderr.ShouldContain(_ivicli.SessionFile);
        await Succeed("mock", "scenario", "show", "demo");
    }

    [Fact]
    [Trait("UserAction", "MK-sremove-11")]
    public async Task The_refusal_names_the_variable_that_binds_the_scenario_on_every_command()
    {
        await Succeed("mock", "scenario", "create", "demo", "--idn", Idn, "--initial", "idle");
        await Succeed("visa", "add", "psu1", "TCPIP::127.0.0.1::1::SOCKET");
        _ivicli.Environment["IVICLI_SCENARIO"] = "demo";
        _ivicli.Environment["IVICLI_SCENARIO_FOR"] = "psu1";

        var removal = await _ivicli.RunAsync("mock", "scenario", "remove", "demo");

        removal.ExitCode.ShouldNotBe(0);
        removal.Stderr.ShouldContain("unset IVICLI_SCENARIO");
    }

    private static string FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port.ToString(
            System.Globalization.CultureInfo.InvariantCulture
        );
    }

    private async Task<IvicliProcess.Outcome> Succeed(params string[] args)
    {
        var outcome = await _ivicli.RunAsync(args);
        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
        return outcome;
    }
}
