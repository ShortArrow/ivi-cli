using IviCli.Application.Backends;
using IviCli.Application.Configuration;
using IviCli.Application.Logging;
using IviCli.Application.Session;
using IviCli.Backends.Fake;
using IviCli.Cli.Commands;
using IviCli.Domain;
using IviCli.Domain.Configuration;
using IviCli.Domain.Devices;
using IviCli.Domain.Mock;
using IviCli.Domain.Session;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace IviCli.Cli;

/// <summary>
/// Applies, before a command runs, the simulations the environment
/// (<c>IVICLI_SCENARIO</c>, which wins) and the session ask for. What is
/// asked for and cannot be read refuses the devices it was asked for, so that
/// none of them reaches its instrument instead (ADR 0026 §18).
/// </summary>
internal static class SimulationStartup
{
    private const string SetDevice =
        "Set IVICLI_SCENARIO_FOR to the device to simulate, or unset IVICLI_SCENARIO";

    private const string SetScenario =
        "Set IVICLI_SCENARIO to a scenario `ivicli mock scenario list` shows, or unset it";

    /// <summary>Activates or refuses, for every device a simulation is asked for.</summary>
    public static async Task ApplyAsync(IServiceProvider services, CancellationToken ct)
    {
        var refusals = services.GetRequiredService<SimulationRefusals>();
        var bindings = services.GetRequiredService<SessionScenarioBindingRefresher>();

        var sessions = services.GetRequiredService<ISessionStore>();
        var loaded = await sessions.LoadAsync(ct);
        var session = (loaded as Result<SessionState, SessionStoreError>.Ok)?.Value;
        if (loaded is Result<SessionState, SessionStoreError>.Error { Err: var unreadable })
        {
            Log.Logger.Warning(
                "cannot read the session file {Path}, which says which devices are simulated: those known from the last save are refused, any other connects to its instrument; repair it, make it readable for this account, or delete it, which clears every scenario binding and the current device",
                SessionFailureMessage.Path
            );
            var doubt = SessionScenarioBindingRefresher.SessionUnreadable(
                SessionFailureMessage.For(unreadable)
            );
            foreach (var device in await sessions.LoadSimulatedDevicesAsync(ct))
            {
                refusals.Refuse(device, doubt);
            }
        }

        var target = await ApplyEnvironmentAsync(services, session, ct);

        foreach (var (device, scenario) in session?.DeviceScenarios ?? [])
        {
            if (device != target)
            {
                await bindings.ReconcileAsync(device, scenario, ct);
            }
        }
    }

    /// <summary>
    /// Applies <c>IVICLI_SCENARIO</c> to the device <c>IVICLI_SCENARIO_FOR</c>
    /// names, or to the current device when that is unset, and returns the
    /// device. Containers and CI runs pre-load a scenario this way without
    /// writing a session first.
    /// </summary>
    private static async Task<DeviceName?> ApplyEnvironmentAsync(
        IServiceProvider services,
        SessionState? session,
        CancellationToken ct
    )
    {
        var rawScenario = Environment.GetEnvironmentVariable("IVICLI_SCENARIO");
        if (string.IsNullOrEmpty(rawScenario))
        {
            return null;
        }
        var refusals = services.GetRequiredService<SimulationRefusals>();
        var bindings = services.GetRequiredService<SessionScenarioBindingRefresher>();

        var rawDevice = Environment.GetEnvironmentVariable("IVICLI_SCENARIO_FOR");
        var target = string.IsNullOrEmpty(rawDevice)
            ? session?.CurrentDevice
            : (DeviceName.From(rawDevice) as Result<DeviceName, DeviceError>.Ok)?.Value;
        if (target is null || !await IsRegisteredAsync(services, target, ct))
        {
            Log.Logger.Warning(
                "IVICLI_SCENARIO simulates no registered device: {Cause}. {Remedy}",
                WhyNoDevice(rawDevice, target, session is not null),
                SetDevice
            );
        }
        if (target is null)
        {
            return null;
        }

        if (
            ScenarioName.From(rawScenario)
            is not Result<ScenarioName, ScenarioNameError>.Ok { Value: var scenario }
        )
        {
            refusals.Refuse(
                target,
                Logged(
                    new SimulationDoubt("IVICLI_SCENARIO is not a valid scenario name", SetScenario)
                )
            );
            bindings.KeepWithoutSession(target);
            return target;
        }

        await bindings.ReconcileAsync(target, scenario, ct, "IVICLI_SCENARIO");
        if (!await RecordAsync(services, session, target, scenario, ct))
        {
            bindings.KeepWithoutSession(target, scenario);
        }
        return target;
    }

    private static string WhyNoDevice(string? rawDevice, DeviceName? target, bool sessionRead) =>
        (string.IsNullOrEmpty(rawDevice), target) switch
        {
            (true, null) when !sessionRead =>
                "IVICLI_SCENARIO applies to the current device, which the session does not tell",
            (true, null) => "IVICLI_SCENARIO names a scenario and no device",
            (true, _) => "IVICLI_SCENARIO applies to the current device, which is not registered",
            (false, null) => "IVICLI_SCENARIO_FOR is not a valid device name",
            (false, _) => "IVICLI_SCENARIO_FOR names a device that is not registered",
        };

    /// <summary>A configuration that cannot be read fails the command by itself.</summary>
    private static async Task<bool> IsRegisteredAsync(
        IServiceProvider services,
        DeviceName device,
        CancellationToken ct
    ) =>
        await services.GetRequiredService<IConfigStore>().LoadAsync(ct)
            is not Result<ConfigDocument, ConfigStoreError>.Ok { Value: var config }
        || config.FindDevice(device) is not null;

    /// <summary>
    /// Records the binding in the session, as <c>mock scenario activate</c>
    /// does: a gateway's refresh takes the session as the source of truth, and
    /// a later <c>activate</c> overrides the variable by writing there last.
    /// Returns false when the session could not take it.
    /// </summary>
    private static async Task<bool> RecordAsync(
        IServiceProvider services,
        SessionState? session,
        DeviceName device,
        ScenarioName scenario,
        CancellationToken ct
    )
    {
        if (session is null)
        {
            return false;
        }
        var saved = await services
            .GetRequiredService<ISessionStore>()
            .SaveAsync(session.BindScenario(device, scenario), ct);
        if (saved is not Result<Unit, SessionStoreError>.Error { Err: var error })
        {
            return true;
        }
        Log.Logger.Write(
            Logging.SerilogConfiguration.ToLogEventLevel(error.Severity),
            error.Cause,
            "{Reason}",
            IviErrorMessages.Render(error)
        );
        return false;
    }

    private static SimulationDoubt Logged(SimulationDoubt doubt)
    {
        Log.Logger.Warning(
            "cannot simulate a device as IVICLI_SCENARIO asks: {Cause}. {Remedy}",
            doubt.Cause,
            doubt.Remedy
        );
        return doubt;
    }
}
