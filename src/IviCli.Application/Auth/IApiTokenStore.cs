using IviCli.Domain;
using IviCli.Domain.Auth;

namespace IviCli.Application.Auth;

/// <summary>
/// Persistence port for the Management API token registry (ADR 0036).
/// The listener and every <c>api token</c> command share the document, so the
/// port offers no way to save one that was read earlier: a change is applied
/// to the current document while no other writer can run.
/// "Token not found" is a handler concern; the store only surfaces
/// read / write IO failures.
/// </summary>
public interface IApiTokenStore
{
    /// <summary>Loads the persisted document. Missing file → <see cref="ApiTokenDocument.Empty"/>.</summary>
    Task<Result<ApiTokenDocument, ApiTokenStoreError>> LoadAsync(CancellationToken ct);

    /// <summary>
    /// Replaces the persisted document with the result of
    /// <paramref name="change"/> applied to it, and returns that result. No
    /// other update, in this process or another, falls between the read and
    /// the write. Nothing is written when <paramref name="change"/> returns
    /// the instance it was given.
    /// </summary>
    Task<Result<ApiTokenDocument, ApiTokenStoreError>> UpdateAsync(
        Func<ApiTokenDocument, ApiTokenDocument> change,
        CancellationToken ct
    );
}

/// <summary>Errors the token store can surface.</summary>
public abstract record ApiTokenStoreError : IviError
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

/// <summary>The token file could not be read.</summary>
public sealed record ApiTokenStoreReadFailure(string Reason, Exception? Inner = null)
    : ApiTokenStoreError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => LogSeverity.Error;

    /// <inheritdoc/>
    public override string Message => "api token store read failed: {Reason}";

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs => new object?[] { Reason };

    /// <inheritdoc/>
    public override Exception? Cause => Inner;
}

/// <summary>The token file could not be written.</summary>
public sealed record ApiTokenStoreWriteFailure(string Reason, Exception? Inner = null)
    : ApiTokenStoreError
{
    /// <inheritdoc/>
    public override LogSeverity Severity => LogSeverity.Error;

    /// <inheritdoc/>
    public override string Message => "api token store write failed: {Reason}";

    /// <inheritdoc/>
    public override IReadOnlyList<object?> LogArgs => new object?[] { Reason };

    /// <inheritdoc/>
    public override Exception? Cause => Inner;
}
