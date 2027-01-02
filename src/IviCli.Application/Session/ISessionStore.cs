using IviCli.Domain;
using IviCli.Domain.Devices;
using IviCli.Domain.Session;

namespace IviCli.Application.Session;

/// <summary>
/// Port for loading and persisting the project's <see cref="SessionState"/>.
/// </summary>
public interface ISessionStore
{
    /// <summary>Loads the current session state.</summary>
    Task<Result<SessionState, SessionStoreError>> LoadAsync(CancellationToken ct);

    /// <summary>
    /// The devices that had a scenario when the session was last saved, for
    /// when <see cref="LoadAsync"/> fails. Empty when that is not known either.
    /// </summary>
    Task<IReadOnlySet<DeviceName>> LoadSimulatedDevicesAsync(CancellationToken ct);

    /// <summary>Persists the supplied session state.</summary>
    Task<Result<Unit, SessionStoreError>> SaveAsync(SessionState state, CancellationToken ct);
}
