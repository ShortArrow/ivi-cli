using System.Collections.Immutable;
using IviCli.Application.Backends;
using IviCli.Domain;
using IviCli.Domain.Devices;
using IviCli.Domain.Mock;
using IviCli.Domain.Scpi;
using IviCli.Domain.Session;
using IviCli.Domain.Visa;
using IviCli.TestKit;
using Microsoft.Extensions.Logging.Abstractions;

namespace IviCli.Backends.Fake.Tests;

/// <summary>
/// Locks in the live re-sync semantics of
/// <see cref="SessionScenarioBindingRefresher"/> (issue: a serving SOCKET
/// gateway must reflect a separate `mock scenario activate` without a
/// restart, but must not reset in-flight scene state for an unchanged
/// binding).
/// </summary>
public sealed class SessionScenarioBindingRefresherTests
{
    private static readonly SceneName Off = SceneName.From("off").ShouldBeOk();
    private static readonly SceneName On = SceneName.From("on").ShouldBeOk();

    private static DeviceName DevName() => DeviceName.From("psu1").ShouldBeOk();

    private static Device Dev() =>
        new(
            DevName(),
            VisaResource.Parse("TCPIP0::host::inst0::INSTR").ShouldBeOk(),
            Timeout.FromMilliseconds(3000).ShouldBeOk()
        );

    private static ScenarioName ScnName(string value) => ScenarioName.From(value).ShouldBeOk();

    private static MockScenario SingleRuleScenario(string name, string match, string response) =>
        MockScenario.SingleScene(
            ScnName(name),
            idnDefault: null,
            rules: ImmutableArray.Create(new MockRule(match, new RuleAction.Respond(response)))
        );

    private static MockScenario PsuStateMachine(string name)
    {
        var offScene = new MockScene(
            Off,
            ImmutableArray.Create(
                new MockRule("OUTP?", new RuleAction.Respond("0")),
                new MockRule("OUTP ON", new RuleAction.Ack(Transition: On))
            )
        );
        var onScene = new MockScene(
            On,
            ImmutableArray.Create(
                new MockRule("OUTP?", new RuleAction.Respond("1")),
                new MockRule("OUTP OFF", new RuleAction.Ack(Transition: Off))
            )
        );
        return new MockScenario(
            ScnName(name),
            InitialScene: Off,
            IdnDefault: null,
            Scenes: ImmutableArray.Create(offScene, onScene)
        );
    }

    private static SessionState SessionWith(string scenarioName) =>
        SessionState.Empty.BindScenario(DevName(), ScnName(scenarioName));

    private static SessionScenarioBindingRefresher Refresher(
        FakeBackend backend,
        FakeScenarioStore scenarios,
        FakeSessionStore sessions
    ) => new(backend, scenarios, sessions, NullLogger<SessionScenarioBindingRefresher>.Instance);

    [Fact]
    public async Task ChangedBinding_ReActivatesToNewScenario()
    {
        // Given a backend bound to scenario "a" but a session now binding "b".
        var scenarioA = SingleRuleScenario("a", "MEAS:VOLT?", "1.00");
        var scenarioB = SingleRuleScenario("b", "MEAS:VOLT?", "2.00");
        var backend = new FakeBackend();
        backend.ActivateScenario(scenarioA, DevName());
        var refresher = Refresher(
            backend,
            new FakeScenarioStore(new[] { scenarioA, scenarioB }),
            new FakeSessionStore(SessionWith("b"))
        );

        // When
        await refresher.RefreshAsync(Dev(), CancellationToken.None);

        // Then the backend now serves scenario "b".
        backend.GetActiveScenario(DevName())!.Name.ShouldBe(ScnName("b"));
        var result = await backend.QueryAsync(
            Dev(),
            ScpiQuery.From("MEAS:VOLT?").ShouldBeOk(),
            CancellationToken.None
        );
        result.ShouldBeOk().ShouldBe("2.00");
    }

    [Fact]
    public async Task UnchangedBinding_PreservesSceneState()
    {
        // Given a backend bound to a state machine, transitioned to "on".
        var scenario = PsuStateMachine("psu");
        var backend = new FakeBackend();
        backend.ActivateScenario(scenario, DevName());
        await backend.WriteAsync(
            Dev(),
            ScpiCommand.From("OUTP ON").ShouldBeOk(),
            CancellationToken.None
        );
        backend.GetCurrentScene(DevName()).ShouldBe(On);

        var refresher = Refresher(
            backend,
            new FakeScenarioStore(new[] { scenario }),
            new FakeSessionStore(SessionWith("psu"))
        );

        // When the session still binds the same scenario.
        await refresher.RefreshAsync(Dev(), CancellationToken.None);

        // Then the current scene is NOT reset to the initial scene.
        backend.GetCurrentScene(DevName()).ShouldBe(On);
    }

    [Fact]
    public async Task NoBindingInSession_DeactivatesExistingBinding()
    {
        // Given a backend bound to a scenario but a session with no binding.
        var scenario = SingleRuleScenario("a", "*IDN?", "FROM,SCENARIO");
        var backend = new FakeBackend();
        backend.ActivateScenario(scenario, DevName());
        var refresher = Refresher(
            backend,
            new FakeScenarioStore(new[] { scenario }),
            new FakeSessionStore(SessionState.Empty)
        );

        // When
        await refresher.RefreshAsync(Dev(), CancellationToken.None);

        // Then the binding is removed.
        backend.GetActiveScenario(DevName()).ShouldBeNull();
        backend.HasActiveScenarioFor(Dev()).ShouldBeFalse();
    }

    [Fact]
    public async Task A_scenario_that_cannot_be_loaded_refuses_the_device_until_it_can()
    {
        var refusals = new SimulationRefusals();
        var backend = new FakeBackend();
        var scenarios = new FakeScenarioStore();
        var refresher = new SessionScenarioBindingRefresher(
            backend,
            scenarios,
            new FakeSessionStore(SessionWith("a")),
            NullLogger<SessionScenarioBindingRefresher>.Instance,
            refusals
        );

        await refresher.RefreshAsync(Dev(), CancellationToken.None);
        refusals.For(Dev()).ShouldNotBeNull().DeviceName.ShouldBe(DevName());

        await scenarios.SaveAsync(
            SingleRuleScenario("a", "*IDN?", "A"),
            overwriteIfExists: false,
            CancellationToken.None
        );
        await refresher.RefreshAsync(Dev(), CancellationToken.None);
        refusals.For(Dev()).ShouldBeNull();
        backend.GetActiveScenario(DevName())!.Name.ShouldBe(ScnName("a"));
    }

    [Fact]
    public async Task A_refusal_ends_when_the_binding_is_cleared()
    {
        var refusals = new SimulationRefusals();
        var refresher = new SessionScenarioBindingRefresher(
            new FakeBackend(),
            new FakeScenarioStore(),
            new FakeSessionStore(),
            NullLogger<SessionScenarioBindingRefresher>.Instance,
            refusals
        );
        await refresher.ReconcileAsync(DevName(), ScnName("gone"), CancellationToken.None);
        refusals.For(Dev()).ShouldNotBeNull();

        await refresher.RefreshAsync(Dev(), CancellationToken.None);

        refusals.For(Dev()).ShouldBeNull();
    }

    [Fact]
    public async Task A_scenario_the_session_could_not_record_stays_active()
    {
        var scenario = SingleRuleScenario("a", "*IDN?", "A");
        var backend = new FakeBackend().ActivateScenario(scenario, DevName());
        var refresher = Refresher(
            backend,
            new FakeScenarioStore(new[] { scenario }),
            new FakeSessionStore()
        );
        refresher.KeepWithoutSession(DevName());

        await refresher.RefreshAsync(Dev(), CancellationToken.None);

        backend.GetActiveScenario(DevName()).ShouldNotBeNull();
    }

    [Fact]
    public async Task A_device_the_unreadable_session_simulates_is_refused_until_it_can_be_read()
    {
        var refusals = new SimulationRefusals();
        var sessions = new FakeSessionStore(SessionWith("a"));
        sessions.FailNextLoadWith("still damaged");
        var refresher = new SessionScenarioBindingRefresher(
            new FakeBackend(),
            new FakeScenarioStore(new[] { SingleRuleScenario("a", "*IDN?", "A") }),
            sessions,
            NullLogger<SessionScenarioBindingRefresher>.Instance,
            refusals
        );

        await refresher.RefreshAsync(Dev(), CancellationToken.None);
        refusals.For(Dev()).ShouldNotBeNull();

        await refresher.RefreshAsync(Dev(), CancellationToken.None);
        refusals.For(Dev()).ShouldBeNull();
    }

    [Fact]
    public async Task A_kept_scenario_follows_the_session_once_the_session_binds_the_device()
    {
        var kept = SingleRuleScenario("a", "*IDN?", "A");
        var bound = SingleRuleScenario("b", "*IDN?", "B");
        var backend = new FakeBackend().ActivateScenario(kept, DevName());
        var sessions = new FakeSessionStore(SessionWith("b"));
        var refresher = Refresher(backend, new FakeScenarioStore(new[] { kept, bound }), sessions);
        refresher.KeepWithoutSession(DevName());

        await refresher.RefreshAsync(Dev(), CancellationToken.None);
        backend.GetActiveScenario(DevName())!.Name.ShouldBe(ScnName("b"));

        await sessions.SaveAsync(SessionState.Empty, CancellationToken.None);
        await refresher.RefreshAsync(Dev(), CancellationToken.None);
        backend.GetActiveScenario(DevName()).ShouldBeNull();
    }

    [Fact]
    public async Task A_session_that_becomes_unreadable_leaves_a_device_it_does_not_simulate_alone()
    {
        var refusals = new SimulationRefusals();
        var sessions = new FakeSessionStore();
        var refresher = new SessionScenarioBindingRefresher(
            new FakeBackend(),
            new FakeScenarioStore(),
            sessions,
            NullLogger<SessionScenarioBindingRefresher>.Instance,
            refusals
        );
        await refresher.RefreshAsync(Dev(), CancellationToken.None);
        refusals.For(Dev()).ShouldBeNull();

        sessions.FailNextLoadWith("damaged");
        await refresher.RefreshAsync(Dev(), CancellationToken.None);

        refusals.For(Dev()).ShouldBeNull();
    }

    [Fact]
    public async Task A_scenario_the_session_could_not_record_is_loaded_once_it_is_restored()
    {
        var refusals = new SimulationRefusals();
        var scenarios = new FakeScenarioStore();
        var refresher = new SessionScenarioBindingRefresher(
            new FakeBackend(),
            scenarios,
            new FakeSessionStore(),
            NullLogger<SessionScenarioBindingRefresher>.Instance,
            refusals
        );
        await refresher.ReconcileAsync(
            DevName(),
            ScnName("a"),
            CancellationToken.None,
            "IVICLI_SCENARIO"
        );
        refresher.KeepWithoutSession(DevName(), ScnName("a"));
        refusals.For(Dev()).ShouldNotBeNull();

        await scenarios.SaveAsync(
            SingleRuleScenario("a", "*IDN?", "A"),
            false,
            CancellationToken.None
        );
        await refresher.RefreshAsync(Dev(), CancellationToken.None);

        refusals.For(Dev()).ShouldBeNull();
    }
}
