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

    private const int ServeAttempts = 5;

    private readonly IvicliProcess _instrument = new();
    private readonly IvicliProcess _ivicli = new();

    public void Dispose()
    {
        _ivicli.Dispose();
        _instrument.Dispose();
    }

    /// <summary>
    /// Given <c>psu1</c>, an instrument that answers <c>*IDN?</c>, registered
    /// between two devices where nothing listens: only a query that reaches
    /// <c>psu1</c> can succeed.
    /// </summary>
    private async Task GivenOnlyPsu1Answers()
    {
        var port = await ServeInstrument();
        await Succeed(_ivicli, "visa", "add", "silent", "TCPIP::127.0.0.1::1::SOCKET");
        await Succeed(_ivicli, "visa", "add", "psu1", $"TCPIP::127.0.0.1::{port}::SOCKET");
        await Succeed(_ivicli, "visa", "add", "silent-too", "TCPIP::127.0.0.1::1::SOCKET");
    }

    /// <summary>
    /// Serves the instrument from a home of its own and returns its port. A
    /// free port can be taken before the server binds it, so a server that
    /// exits is started again on another one.
    /// </summary>
    private async Task<int> ServeInstrument()
    {
        await Succeed(
            _instrument,
            ["mock", "scenario", "create", "dmm", "--idn", Idn, "--initial", "idle"]
        );
        await Succeed(
            _instrument,
            ["mock", "rule", "add", "dmm", "--in", "idle", "--match", "*IDN?", "--respond", Idn]
        );
        for (var attempt = 1; ; attempt++)
        {
            var port = LoopbackGateway.FreePort();
            string[] serve =
            [
                "mock",
                "serve",
                "dmm",
                "--type",
                "socket",
                "--port",
                $"{port}",
                "--alias",
                $"served{attempt}",
            ];
            try
            {
                await _instrument.StartAsync("SOCKET gateway listening on", serve);
                return port;
            }
            catch (InvalidOperationException) when (attempt < ServeAttempts) { }
        }
    }

    private static async Task Succeed(IvicliProcess ivicli, params string[] args)
    {
        var outcome = await ivicli.RunAsync(args);
        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
    }

    [Fact]
    [Trait("UserAction", "VI-query-01")]
    public async Task An_explicit_alias_prints_the_response_and_exits_zero()
    {
        await GivenOnlyPsu1Answers();
        await Succeed(_ivicli, "visa", "use", "silent");

        var outcome = await _ivicli.RunAsync("visa", "query", "psu1", "*IDN?");

        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
        outcome.Stdout.TrimEnd().ShouldBe(Idn);
    }

    [Fact]
    [Trait("UserAction", "VI-query-02")]
    public async Task The_current_device_answers_a_query_with_no_alias()
    {
        await GivenOnlyPsu1Answers();
        await Succeed(_ivicli, "visa", "use", "psu1");

        var outcome = await _ivicli.RunAsync("visa", "query", "*IDN?");

        outcome.ExitCode.ShouldBe(0, outcome.Stderr);
        outcome.Stdout.TrimEnd().ShouldBe(Idn);
    }
}
