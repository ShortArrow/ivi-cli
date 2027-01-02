using System.Net;
using System.Net.Sockets;
using Shouldly;

namespace IviCli.Cli.Tests.UserActions;

/// <summary>
/// The rows of docs/user-behaviour.md in which a simulation is asked for and
/// cannot be read, acted out with the real <c>ivicli</c>. A listener on this
/// machine stands in for the instrument, so a test sees whether anything
/// connected to it.
/// </summary>
public sealed class SimulatedDeviceUserActions : IDisposable
{
    private const string Idn = "ACME,DMM-1000,SN42,2.1";
    private const int ConfigurationError = 4;

    private readonly IvicliProcess _ivicli = new();
    private readonly TcpListener _instrument = new(IPAddress.Loopback, 0);
    private readonly TcpListener _otherInstrument = new(IPAddress.Loopback, 0);

    public SimulatedDeviceUserActions()
    {
        _instrument.Start();
        _otherInstrument.Start();
    }

    public void Dispose()
    {
        _ivicli.Dispose();
        _instrument.Dispose();
        _otherInstrument.Dispose();
    }

    private int InstrumentPort => ((IPEndPoint)_instrument.LocalEndpoint).Port;

    private int OtherInstrumentPort => ((IPEndPoint)_otherInstrument.LocalEndpoint).Port;

    /// <summary>A way in which the simulation of psu1 can be broken.</summary>
    public enum Broken
    {
        ScenarioGone,
        ScenarioDamaged,
        SessionDamaged,
        SessionEmpty,
        SessionNamesAnInvalidScenario,
        VariableNamesAnUnknownScenario,
        VariableNamesAnInvalidScenario,
    }

    [Theory]
    [InlineData(Broken.ScenarioGone)]
    [InlineData(Broken.ScenarioDamaged)]
    [InlineData(Broken.SessionDamaged)]
    [InlineData(Broken.SessionEmpty)]
    [InlineData(Broken.SessionNamesAnInvalidScenario)]
    [InlineData(Broken.VariableNamesAnUnknownScenario)]
    [InlineData(Broken.VariableNamesAnInvalidScenario)]
    [Trait("UserAction", "VI-write-15")]
    public async Task A_broken_simulation_stops_the_simulated_device_and_no_other(Broken broken)
    {
        await BindPsu1ToDemo();
        await AddPsu2();
        await Break(broken);

        await Succeed("visa", "write", "psu2", "OUTP ON");
        _otherInstrument.Pending().ShouldBeTrue("psu2, which is not simulated, was stopped");

        ShouldBeRefused(await _ivicli.RunAsync("visa", "write", "psu1", "OUTP ON"));
    }

    private Task Break(Broken how)
    {
        switch (how)
        {
            case Broken.ScenarioGone:
                File.Delete(_ivicli.ScenarioFile("demo"));
                return Task.CompletedTask;
            case Broken.ScenarioDamaged:
                return WriteFile(_ivicli.ScenarioFile("demo"), "[[broken");
            case Broken.SessionDamaged:
                return DamageSession();
            case Broken.SessionEmpty:
                return WriteFile(_ivicli.SessionFile, "");
            case Broken.SessionNamesAnInvalidScenario:
                return WriteFile(
                    _ivicli.SessionFile,
                    """{"device_scenarios":{"psu1":"not valid!"}}"""
                );
            case Broken.VariableNamesAnUnknownScenario:
                SimulateByVariable("nosuch", "psu1");
                return Task.CompletedTask;
            case Broken.VariableNamesAnInvalidScenario:
                SimulateByVariable("bad!", "psu1");
                return Task.CompletedTask;
            default:
                throw new ArgumentOutOfRangeException(nameof(how));
        }
    }

    [Fact]
    [Trait("UserAction", "VI-write-10")]
    public async Task A_write_is_refused_when_the_scenario_file_is_gone()
    {
        await BindPsu1ToDemo();
        File.Delete(_ivicli.ScenarioFile("demo"));

        var write = await _ivicli.RunAsync("visa", "write", "psu1", "OUTP ON");

        ShouldBeRefused(write, "scenario 'demo'", "ivicli mock scenario deactivate --for psu1");
    }

    [Fact]
    [Trait("UserAction", "VI-write-11")]
    public async Task A_write_is_refused_when_the_scenario_file_is_damaged()
    {
        await BindPsu1ToDemo();
        await File.AppendAllTextAsync(
            _ivicli.ScenarioFile("demo"),
            "\n[[broken",
            TestContext.Current.CancellationToken
        );

        var write = await _ivicli.RunAsync("visa", "write", "psu1", "OUTP ON");

        ShouldBeRefused(write, "scenario 'demo'", "ivicli mock scenario deactivate --for psu1");
    }

    [Theory]
    [InlineData("{broken")]
    [InlineData("")]
    [Trait("UserAction", "VI-write-12")]
    public async Task A_write_is_refused_when_the_session_file_is_damaged(string content)
    {
        await BindPsu1ToDemo();
        await File.WriteAllTextAsync(
            _ivicli.SessionFile,
            content,
            TestContext.Current.CancellationToken
        );

        var write = await _ivicli.RunAsync("visa", "write", "psu1", "OUTP ON");

        ShouldBeRefused(write, _ivicli.SessionFile);
    }

    [Theory]
    [InlineData("nosuch", "psu1", "IVICLI_SCENARIO")]
    [InlineData("bad!", "psu1", "IVICLI_SCENARIO")]
    [Trait("UserAction", "VI-write-13")]
    public async Task A_write_is_refused_when_the_environment_names_no_usable_scenario_for_the_device(
        string scenario,
        string device,
        string variable
    )
    {
        await AddPsu1AndDemo();
        SimulateByVariable(scenario, device);

        var write = await _ivicli.RunAsync("visa", "write", "psu1", "OUTP ON");

        ShouldBeRefused(write, variable);
    }

    [Theory]
    [InlineData("bad!")]
    [InlineData(null)]
    [InlineData("psu9")]
    [Trait("UserAction", "VI-write-16")]
    public async Task A_variable_that_names_no_registered_device_stops_no_instrument(string? device)
    {
        await AddPsu1AndDemo();
        SimulateByVariable("demo", device);

        var write = await Succeed("visa", "write", "psu1", "OUTP ON");

        _instrument.Pending().ShouldBeTrue();
        write.Stderr.ShouldContain("IVICLI_SCENARIO");
    }

    [Fact]
    [Trait("UserAction", "VI-write-17")]
    public async Task A_write_reaches_the_instrument_when_nothing_says_which_devices_are_simulated()
    {
        await BindPsu1ToDemo();
        await DamageSession();
        File.Delete(_ivicli.SimulatedDevicesFile);

        var write = await Succeed("visa", "write", "psu1", "OUTP ON");

        _instrument.Pending().ShouldBeTrue();
        write.Stderr.ShouldContain(_ivicli.SessionFile);
    }

    [Fact]
    [Trait("UserAction", "VI-write-14")]
    public async Task A_write_reaches_the_instrument_when_there_is_no_session_file()
    {
        await AddPsu1AndDemo();
        File.Exists(_ivicli.SessionFile).ShouldBeFalse();

        await Succeed("visa", "write", "psu1", "OUTP ON");

        _instrument.Pending().ShouldBeTrue();
    }

    [Theory]
    [InlineData("visa", "query", "psu1", "*IDN?")]
    [InlineData("visa", "read", "psu1")]
    [InlineData("visa", "monitor", "*IDN?", "--device", "psu1", "--count", "1")]
    public async Task Every_command_that_talks_to_the_device_is_refused(params string[] command)
    {
        await BindPsu1ToDemo();
        File.Delete(_ivicli.ScenarioFile("demo"));

        ShouldBeRefused(await _ivicli.RunAsync(command), "scenario 'demo'");
    }

    [Fact]
    [Trait("UserAction", "VD-status-09")]
    public async Task The_status_says_which_device_was_not_connected_and_why()
    {
        await BindPsu1ToDemo();
        File.Delete(_ivicli.ScenarioFile("demo"));

        var status = await _ivicli.RunAsync("visa", "status", "psu1");

        _instrument.Pending().ShouldBeFalse("the instrument was reached");
        status.Stdout.ShouldContain("device psu1 was not connected: scenario 'demo'");
    }

    /// <summary>
    /// A gateway's client sees only a closed connection, so the log, whose
    /// values are cut when long, has to name the file whole.
    /// </summary>
    [Fact]
    public async Task The_log_names_the_session_file_that_cannot_be_read()
    {
        await BindPsu1ToDemo();
        await File.WriteAllTextAsync(
            _ivicli.SessionFile,
            "{broken",
            TestContext.Current.CancellationToken
        );

        (await Succeed("visa", "list")).Stderr.ShouldContain(_ivicli.SessionFile);
    }

    [Fact]
    [Trait("UserAction", "MK-sdeact-07")]
    public async Task A_binding_to_a_scenario_that_is_gone_can_be_cleared()
    {
        await BindPsu1ToDemo();
        File.Delete(_ivicli.ScenarioFile("demo"));

        await Succeed("mock", "scenario", "deactivate", "--for", "psu1");

        await Succeed("visa", "write", "psu1", "OUTP ON");
        _instrument.Pending().ShouldBeTrue();
    }

    [Fact]
    [Trait("UserAction", "SV-start-11")]
    public async Task A_gateway_started_without_the_scenario_does_not_reach_the_instrument()
    {
        await BindPsu1ToDemo();
        File.Delete(_ivicli.ScenarioFile("demo"));
        var port = await StartGateway();

        (await Ask(port)).ShouldBeEmpty();
        _instrument.Pending().ShouldBeFalse();
    }

    [Fact]
    [Trait("UserAction", "SV-start-12")]
    public async Task A_gateway_started_with_an_invalid_scenario_name_does_not_reach_the_instrument()
    {
        await AddPsu1AndDemo();
        _ivicli.Environment["IVICLI_SCENARIO"] = "bad!";
        _ivicli.Environment["IVICLI_SCENARIO_FOR"] = "psu1";
        var port = await StartGateway();

        (await Ask(port)).ShouldBeEmpty();
        _instrument.Pending().ShouldBeFalse();
    }

    [Fact]
    [Trait("UserAction", "SV-start-13")]
    public async Task A_gateway_keeps_the_scenario_of_the_environment_when_a_damaged_session_is_deleted()
    {
        await BindPsu1ToDemo();
        await File.WriteAllTextAsync(
            _ivicli.SessionFile,
            "{broken",
            TestContext.Current.CancellationToken
        );
        _ivicli.Environment["IVICLI_SCENARIO"] = "demo";
        _ivicli.Environment["IVICLI_SCENARIO_FOR"] = "psu1";
        var port = await StartGateway();
        (await Ask(port)).TrimEnd().ShouldBe(Idn);

        File.Delete(_ivicli.SessionFile);

        (await Ask(port)).TrimEnd().ShouldBe(Idn);
        _instrument.Pending().ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("UserAction", "SV-start-14")]
    public async Task A_gateway_serves_an_instrument_while_the_session_is_damaged(bool fromTheStart)
    {
        await BindPsu1ToDemo();
        await AddPsu2();
        if (fromTheStart)
        {
            await DamageSession();
        }
        var port = await StartGateway("psu2");
        await DamageSession();

        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port, TestContext.Current.CancellationToken);
        await client
            .GetStream()
            .WriteAsync("OUTP ON\n"u8.ToArray(), TestContext.Current.CancellationToken);

        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var reached = await _otherInstrument.AcceptTcpClientAsync(deadline.Token);
        reached.Connected.ShouldBeTrue();
    }

    private async Task<int> StartGateway(string device = "psu1")
    {
        var port = FreePort();
        var portText = port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await Succeed(
            "server",
            "add",
            "gw",
            "--type",
            "socket",
            "--bind",
            "127.0.0.1",
            "--port",
            portText
        );
        await Succeed("server", "route", "add", "gw", portText, device);
        await _ivicli.StartAsync("listening on", "server", "start", "gw");
        return port;
    }

    /// <summary>What the gateway answers to <c>*IDN?</c>; empty when it ends the connection.</summary>
    private static async Task<string> Ask(int port)
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port, deadline.Token);
        try
        {
            await client.GetStream().WriteAsync("*IDN?\n"u8.ToArray(), deadline.Token);
            var buffer = new byte[256];
            var read = await client.GetStream().ReadAsync(buffer, deadline.Token);
            return System.Text.Encoding.ASCII.GetString(buffer, 0, read);
        }
        catch (IOException)
        {
            return "";
        }
    }

    private void ShouldBeRefused(IvicliProcess.Outcome outcome, params string[] said)
    {
        _instrument.Pending().ShouldBeFalse("the instrument was reached");
        outcome.ExitCode.ShouldBe(ConfigurationError, outcome.Stderr);
        var error = outcome
            .Stderr.Split('\n')
            .Single(l => l.StartsWith("error: ", StringComparison.Ordinal));
        error.ShouldContain("psu1");
        error.ShouldContain($"TCPIP0::127.0.0.1::{InstrumentPort}::SOCKET");
        foreach (var text in said)
        {
            error.ShouldContain(text);
        }
    }

    private async Task BindPsu1ToDemo()
    {
        await AddPsu1AndDemo();
        await Succeed("mock", "scenario", "activate", "demo", "--for", "psu1");
    }

    private async Task AddPsu1AndDemo()
    {
        await Succeed("mock", "scenario", "create", "demo", "--idn", Idn, "--initial", "idle");
        await Succeed("visa", "add", "psu1", $"TCPIP::127.0.0.1::{InstrumentPort}::SOCKET");
    }

    private Task<IvicliProcess.Outcome> AddPsu2() =>
        Succeed("visa", "add", "psu2", $"TCPIP::127.0.0.1::{OtherInstrumentPort}::SOCKET");

    private void SimulateByVariable(string scenario, string? device)
    {
        _ivicli.Environment["IVICLI_SCENARIO"] = scenario;
        if (device is not null)
        {
            _ivicli.Environment["IVICLI_SCENARIO_FOR"] = device;
        }
    }

    private Task DamageSession() => WriteFile(_ivicli.SessionFile, "{broken");

    private static Task WriteFile(string path, string content) =>
        File.WriteAllTextAsync(path, content, TestContext.Current.CancellationToken);

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    private async Task<IvicliProcess.Outcome> Succeed(params string[] args)
    {
        var outcome = await _ivicli.RunAsync(args);
        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
        return outcome;
    }
}
