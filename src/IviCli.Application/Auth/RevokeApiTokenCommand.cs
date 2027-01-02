using IviCli.Domain;
using IviCli.Domain.Auth;

namespace IviCli.Application.Auth;

/// <summary>Command DTO for <c>ivicli api token revoke &lt;id&gt;</c>.</summary>
public sealed record RevokeApiTokenCommand(string Id);

/// <summary>Application handler that removes every token with an id.</summary>
public sealed class RevokeApiTokenCommandHandler
{
    private readonly IApiTokenStore _store;

    /// <summary>Creates a new handler.</summary>
    public RevokeApiTokenCommandHandler(IApiTokenStore store)
    {
        _store = store;
    }

    /// <summary>Returns the first token it removed on success, or an error.</summary>
    public async Task<Result<ApiToken, RevokeApiTokenError>> HandleAsync(
        RevokeApiTokenCommand command,
        CancellationToken ct
    )
    {
        ApiToken? target = null;
        var update = await _store.UpdateAsync(
            document =>
            {
                target = document.Tokens.FirstOrDefault(t =>
                    string.Equals(t.Id, command.Id, StringComparison.OrdinalIgnoreCase)
                );
                return target is null ? document : document.Remove(target.Id) ?? document;
            },
            ct
        );
        if (update is Result<ApiTokenDocument, ApiTokenStoreError>.Error err)
        {
            return Result.Failure<ApiToken, RevokeApiTokenError>(
                new RevokeApiTokenStoreFailure(err.Err)
            );
        }
        if (target is null)
        {
            return Result.Failure<ApiToken, RevokeApiTokenError>(
                new RevokeApiTokenUnknown(command.Id)
            );
        }
        return Result.Success<ApiToken, RevokeApiTokenError>(target);
    }
}

/// <summary>Errors the revoke handler can surface.</summary>
public abstract record RevokeApiTokenError : IviError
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

/// <summary>No token with the supplied id exists.</summary>
public sealed record RevokeApiTokenUnknown(string Id) : RevokeApiTokenError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => LogSeverity.Warning;

    /// <inheritdoc/>
    public override string Message => "no API token with id {Id}";

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs => new object?[] { Id };
}

/// <summary>Underlying store failed during load or save.</summary>
public sealed record RevokeApiTokenStoreFailure(ApiTokenStoreError Inner) : RevokeApiTokenError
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
