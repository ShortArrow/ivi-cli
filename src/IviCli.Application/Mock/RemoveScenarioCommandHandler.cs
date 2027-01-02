using System.Collections.Immutable;
using IviCli.Application.Audit;
using IviCli.Application.Configuration;
using IviCli.Application.Session;
using IviCli.Domain;
using IviCli.Domain.Configuration;
using IviCli.Domain.Mock;
using IviCli.Domain.Session;
using IviCli.Domain.Visa;

namespace IviCli.Application.Mock;

/// <summary>Removes a scenario no device is bound to from the store.</summary>
public sealed class RemoveScenarioCommandHandler
{
    private readonly IScenarioStore _store;
    private readonly ISessionStore _session;
    private readonly IConfigStore _config;
    private readonly IAuditLog _audit;
    private readonly IAuditSubject _subject;
    private readonly TimeProvider _time;

    /// <summary>Creates a new handler.</summary>
    public RemoveScenarioCommandHandler(
        IScenarioStore store,
        ISessionStore session,
        IConfigStore config,
        IAuditLog? audit = null,
        IAuditSubject? subject = null,
        TimeProvider? time = null
    )
    {
        _store = store;
        _session = session;
        _config = config;
        _audit = audit ?? NullAuditLog.Instance;
        _subject = subject ?? new StaticAuditSubject("unknown");
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Executes the removal.</summary>
    public async Task<Result<ScenarioName, RemoveScenarioError>> HandleAsync(
        RemoveScenarioCommand command,
        CancellationToken ct
    )
    {
        if (
            ScenarioName.From(command.Name)
            is not Result<ScenarioName, ScenarioNameError>.Ok { Value: var name }
        )
        {
            return Result.Failure<ScenarioName, RemoveScenarioError>(
                new RemoveScenarioInvalidName(command.Name)
            );
        }

        if (await RefusalForUseAsync(name, ct) is { } refusal)
        {
            return Result.Failure<ScenarioName, RemoveScenarioError>(refusal);
        }

        var deleteResult = await _store.DeleteAsync(name, ct);
        if (deleteResult is Result<Unit, ScenarioStoreError>.Ok)
        {
            await _audit.AppendAsync(
                new ConfigMutated(_time.GetUtcNow(), "scenario.remove", name.Value, _subject.Get()),
                ct
            );
            return Result.Success<ScenarioName, RemoveScenarioError>(name);
        }
        return deleteResult switch
        {
            Result<Unit, ScenarioStoreError>.Error { Err: ScenarioNotFound } => Result.Failure<
                ScenarioName,
                RemoveScenarioError
            >(new RemoveScenarioNotFound(name)),
            Result<Unit, ScenarioStoreError>.Error err => Result.Failure<
                ScenarioName,
                RemoveScenarioError
            >(new RemoveScenarioStoreFailure(err.Err)),
            _ => throw new InvalidOperationException("unknown Result variant"),
        };
    }

    private async Task<RemoveScenarioError?> RefusalForUseAsync(
        ScenarioName name,
        CancellationToken ct
    )
    {
        if (
            await _store.ExistsAsync(name, ct) is Result<bool, ScenarioStoreError>.Ok
            {
                Value: false
            }
        )
        {
            return null;
        }
        var loaded = await _session.LoadAsync(ct);
        if (loaded is Result<SessionState, SessionStoreError>.Error { Err: var unreadable })
        {
            return new RemoveScenarioSessionFailure(unreadable);
        }
        var session = ((Result<SessionState, SessionStoreError>.Ok)loaded).Value;
        var bound = session
            .DeviceScenarios.Where(b => b.Value == name)
            .Select(b => b.Key)
            .OrderBy(d => d.Value, StringComparer.Ordinal)
            .ToImmutableArray();
        if (bound.IsEmpty)
        {
            return null;
        }
        var config = await _config.LoadAsync(ct)
            is Result<ConfigDocument, ConfigStoreError>.Ok { Value: var document }
            ? document
            : ConfigDocument.Empty;
        return new RemoveScenarioInUse(
            name,
            [
                .. bound.Select(d => new ScenarioUse(
                    d,
                    config.FindDevice(d)?.Resource,
                    IsServed: config.FindDevice(d)?.Resource is VisaResource.Mock
                        && config.Servers.Any(s => s.Name.Value == d.Value)
                )),
            ]
        );
    }
}
