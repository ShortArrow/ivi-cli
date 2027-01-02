using System.Collections.Immutable;
using IviCli.Application.Session;
using IviCli.Domain;
using IviCli.Domain.Devices;
using IviCli.Domain.Mock;
using IviCli.Domain.Visa;

namespace IviCli.Application.Mock;

/// <summary>Command DTO for removing a scenario.</summary>
public sealed record RemoveScenarioCommand(string Name);

/// <summary>Outcomes the remove command can fail with.</summary>
public abstract record RemoveScenarioError : IviError
{
    /// <inheritdoc/>
    public abstract LogSeverity Severity { get; }

    /// <inheritdoc/>
    public abstract string Message { get; }

    /// <inheritdoc/>
    public virtual IReadOnlyList<object?> LogArgs => Array.Empty<object?>();

    /// <inheritdoc/>
    public virtual Exception? Cause => null;
}

/// <summary>The scenario name failed validation.</summary>
public sealed record RemoveScenarioInvalidName(string Raw) : RemoveScenarioError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => LogSeverity.Warning;

    /// <inheritdoc/>
    public override string Message => "invalid scenario name: {Raw}";

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs => new object?[] { Raw };
}

/// <summary>The scenario does not exist.</summary>
public sealed record RemoveScenarioNotFound(ScenarioName Name) : RemoveScenarioError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => LogSeverity.Warning;

    /// <inheritdoc/>
    public override string Message => "scenario not found: {Name}";

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs => new object?[] { Name };
}

/// <summary>A device bound to the scenario to remove.</summary>
/// <param name="Device">The device.</param>
/// <param name="Resource">Its resource, or null when the configuration does not say.</param>
/// <param name="IsServed">True when <c>mock serve</c> registered it with a server of its own.</param>
public sealed record ScenarioUse(DeviceName Device, VisaResource? Resource, bool IsServed);

/// <summary>Devices are bound to the scenario, so it was kept.</summary>
public sealed record RemoveScenarioInUse(ScenarioName Name, ImmutableArray<ScenarioUse> Uses)
    : RemoveScenarioError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => LogSeverity.Warning;

    /// <inheritdoc/>
    public override string Message => "scenario {Name} is in use by {Devices}";

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs =>
        new object?[] { Name, string.Join(", ", Uses.Select(u => u.Device.Value)) };
}

/// <summary>The session, which says whether the scenario is in use, could not be read.</summary>
public sealed record RemoveScenarioSessionFailure(SessionStoreError Inner) : RemoveScenarioError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => Inner.Severity;

    /// <inheritdoc/>
    public override string Message => Inner.Message;

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs => Inner.LogArgs;

    /// <inheritdoc/>
    public override Exception? Cause => Inner.Cause;
}

/// <summary>The scenario store could not be written.</summary>
public sealed record RemoveScenarioStoreFailure(ScenarioStoreError Inner) : RemoveScenarioError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => Inner.Severity;

    /// <inheritdoc/>
    public override string Message => Inner.Message;

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs => Inner.LogArgs;

    /// <inheritdoc/>
    public override Exception? Cause => Inner.Cause;
}
