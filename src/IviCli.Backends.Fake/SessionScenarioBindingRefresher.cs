using System.Collections.Concurrent;
using IviCli.Application.Backends;
using IviCli.Application.Logging;
using IviCli.Application.Mock;
using IviCli.Application.Session;
using IviCli.Domain;
using IviCli.Domain.Devices;
using IviCli.Domain.Mock;
using IviCli.Domain.Session;
using Microsoft.Extensions.Logging;

namespace IviCli.Backends.Fake;

/// <summary>
/// <see cref="IScenarioBindingRefresher"/> backed by the persisted
/// session and scenario stores. Reconciles the running
/// <see cref="FakeBackend"/>'s in-memory binding for a device against the
/// session's <c>DeviceScenarios</c>, re-applying only when the bound
/// scenario name changed so scene / transition state is preserved for
/// unchanged bindings. A binding whose scenario cannot be loaded makes
/// <see cref="SimulationRefusals"/> refuse the device, so that it does not
/// reach its instrument instead.
/// </summary>
public sealed class SessionScenarioBindingRefresher : IScenarioBindingRefresher
{
    private readonly FakeBackend _fake;
    private readonly IScenarioStore _scenarios;
    private readonly ISessionStore _sessions;
    private readonly ILogger<SessionScenarioBindingRefresher> _logger;
    private readonly SimulationRefusals _refusals;
    private readonly ConcurrentDictionary<DeviceName, byte> _unsaved = new();

    /// <summary>Creates a refresher over the supplied backend and stores.</summary>
    public SessionScenarioBindingRefresher(
        FakeBackend fake,
        IScenarioStore scenarios,
        ISessionStore sessions,
        ILogger<SessionScenarioBindingRefresher> logger,
        SimulationRefusals? refusals = null
    )
    {
        _fake = fake;
        _scenarios = scenarios;
        _sessions = sessions;
        _logger = logger;
        _refusals = refusals ?? new SimulationRefusals();
    }

    /// <inheritdoc/>
    public async Task RefreshAsync(Device device, CancellationToken ct)
    {
        var read = await _sessions.LoadAsync(ct);
        if (read is Result<SessionState, SessionStoreError>.Error { Err: var unreadable })
        {
            RefuseUnlessSimulated(device.Name, IviErrorMessages.Render(unreadable));
            return;
        }
        var session = ((Result<SessionState, SessionStoreError>.Ok)read).Value;
        _refusals.SessionWasRead();
        var desired = session.GetActiveScenario(device.Name);
        if (desired is not null)
        {
            _unsaved.TryRemove(device.Name, out _);
        }
        await ReconcileAsync(device.Name, desired, ct);
    }

    /// <summary>
    /// A device already answering from a scenario goes on doing so; any other
    /// may have been given one that can no longer be read.
    /// </summary>
    private void RefuseUnlessSimulated(DeviceName device, string reason)
    {
        if (_fake.GetActiveScenario(device) is not null)
        {
            return;
        }
        _logger.LogWarning(
            "cannot read whether device {Device} is simulated, so it is not connected: {Reason}",
            device.Value,
            reason
        );
        _refusals.RefuseAllUntilSessionIsRead(
            new SimulationDoubt(
                "the session, which says whether it is simulated, cannot be read",
                reason
            )
        );
    }

    /// <summary>
    /// Makes <paramref name="device"/> answer from <paramref name="desired"/>,
    /// or from no scenario when it is null. When <paramref name="desired"/>
    /// cannot be loaded, the scenario already active stays, and without one
    /// the device is refused.
    /// </summary>
    /// <param name="device">The device.</param>
    /// <param name="desired">The scenario bound to it.</param>
    /// <param name="ct">Cancels the load.</param>
    /// <param name="variable">The environment variable that named the scenario, if one did.</param>
    public async Task ReconcileAsync(
        DeviceName device,
        ScenarioName? desired,
        CancellationToken ct,
        string? variable = null
    )
    {
        var current = _fake.GetActiveScenario(device)?.Name;
        if (desired is null)
        {
            if (_unsaved.ContainsKey(device))
            {
                return;
            }
            _refusals.Settle(device);
            if (current is not null)
            {
                _fake.DeactivateScenario(device);
            }
            return;
        }

        if (desired == current)
        {
            return;
        }

        var loaded = await _scenarios.LoadAsync(desired, ct);
        if (loaded is Result<MockScenario, ScenarioStoreError>.Ok { Value: var scenario })
        {
            _fake.ActivateScenario(scenario, device);
            _refusals.Settle(device);
            return;
        }

        var reason = IviErrorMessages.Render(
            ((Result<MockScenario, ScenarioStoreError>.Error)loaded).Err
        );
        if (current is not null)
        {
            _logger.LogWarning(
                "could not load scenario {Name} for device {Device}, which keeps its current scenario: {Reason}",
                desired.Value,
                device.Value,
                reason
            );
            return;
        }
        _logger.LogWarning(
            "could not load scenario {Name} for device {Device}, which is not connected: {Reason}",
            desired.Value,
            device.Value,
            reason
        );
        var doubt = Doubt(device, desired, reason, variable);
        if (variable is not null || _refusals.DoubtAbout(device)?.Cause != doubt.Cause)
        {
            _refusals.Refuse(device, doubt);
        }
    }

    /// <summary>
    /// Keeps <paramref name="device"/>'s scenario although the session does
    /// not name it, for a binding that could not be saved there. Ends when the
    /// session binds the device.
    /// </summary>
    public void KeepWithoutSession(DeviceName device) => _unsaved[device] = 0;

    private static SimulationDoubt Doubt(
        DeviceName device,
        ScenarioName scenario,
        string reason,
        string? variable
    )
    {
        var clear = $"ivicli mock scenario deactivate --for {device.Value}";
        return new SimulationDoubt(
            $"scenario '{scenario.Value}', which simulates it, cannot be loaded",
            variable is null
                ? $"{reason}. Restore the scenario, or run `{clear}` to use the instrument"
                : $"{reason}. Set {variable} to a scenario `ivicli mock scenario list` shows; to use the instrument, unset it and run `{clear}`"
        );
    }
}
