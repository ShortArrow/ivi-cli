using System.Collections.Concurrent;
using IviCli.Domain.Devices;

namespace IviCli.Application.Backends;

/// <summary>Why it is not known how a device is simulated, and what settles it.</summary>
/// <param name="Cause">The cause, free of local paths: it also goes to remote clients.</param>
/// <param name="Remedy">What the person at this machine can do; may name local files.</param>
public sealed record SimulationDoubt(string Cause, string Remedy);

/// <summary>
/// The devices a simulation was asked for, by a binding in the session or by
/// the environment, without its being readable. An
/// <see cref="IBackendFactory"/> does not connect such a device to its
/// instrument: the user believes that nothing real is listening
/// (ADR 0026 §18).
/// </summary>
public sealed class SimulationRefusals
{
    private readonly ConcurrentDictionary<DeviceName, SimulationDoubt> _devices = new();
    private volatile SimulationDoubt? _environment;
    private volatile SimulationDoubt? _session;

    /// <summary>
    /// The error for connecting <paramref name="device"/> to its instrument,
    /// or null when it may be connected.
    /// </summary>
    public SimulationUnreadable? For(Device device)
    {
        var doubt = _devices.GetValueOrDefault(device.Name) ?? _session ?? _environment;
        return doubt is null ? null : new SimulationUnreadable(device.Name, device.Resource, doubt);
    }

    /// <summary>The doubt about one device's own scenario, or null.</summary>
    public SimulationDoubt? DoubtAbout(DeviceName device) => _devices.GetValueOrDefault(device);

    /// <summary>Refuses one device until <see cref="Settle"/>.</summary>
    public void Refuse(DeviceName device, SimulationDoubt doubt) => _devices[device] = doubt;

    /// <summary>Withdraws the refusal of one device's own scenario.</summary>
    public void Settle(DeviceName device) => _devices.TryRemove(device, out _);

    /// <summary>
    /// Refuses every device for the life of the process: the environment asks
    /// for a simulation without naming a device it can apply to.
    /// </summary>
    public void RefuseAllForEnvironment(SimulationDoubt doubt) => _environment = doubt;

    /// <summary>Refuses every device until the session has been read.</summary>
    public void RefuseAllUntilSessionIsRead(SimulationDoubt doubt) => _session = doubt;

    /// <summary>Withdraws <see cref="RefuseAllUntilSessionIsRead"/>.</summary>
    public void SessionWasRead() => _session = null;
}
