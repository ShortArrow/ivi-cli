using IviCli.Application.Auth;
using IviCli.Domain;
using IviCli.Domain.Auth;

namespace IviCli.TestKit;

/// <summary>
/// In-memory <see cref="IApiTokenStore"/> for tests. Mirrors
/// <see cref="FakeConfigStore"/>'s fault-injection surface
/// (<see cref="FailNextLoadWith"/> / <see cref="FailNextSaveWith"/>).
/// </summary>
public sealed class FakeApiTokenStore : IApiTokenStore
{
    private readonly object _gate = new();
    private ApiTokenDocument _document;
    private ApiTokenStoreError? _nextLoadFailure;
    private ApiTokenStoreError? _nextSaveFailure;

    /// <summary>Creates an empty store.</summary>
    public FakeApiTokenStore()
        : this(ApiTokenDocument.Empty) { }

    /// <summary>Creates a store seeded with <paramref name="initial"/>.</summary>
    public FakeApiTokenStore(ApiTokenDocument initial)
    {
        _document = initial;
    }

    /// <summary>The current document (mirrors what would be on disk).</summary>
    public ApiTokenDocument Current => _document;

    /// <inheritdoc/>
    public Task<Result<ApiTokenDocument, ApiTokenStoreError>> LoadAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (_nextLoadFailure is { } failure)
        {
            _nextLoadFailure = null;
            return Task.FromResult(Result.Failure<ApiTokenDocument, ApiTokenStoreError>(failure));
        }
        return Task.FromResult(Result.Success<ApiTokenDocument, ApiTokenStoreError>(_document));
    }

    /// <inheritdoc/>
    public Task<Result<ApiTokenDocument, ApiTokenStoreError>> UpdateAsync(
        Func<ApiTokenDocument, ApiTokenDocument> change,
        CancellationToken ct
    )
    {
        ct.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_nextLoadFailure is { } readFailure)
            {
                _nextLoadFailure = null;
                return Task.FromResult(
                    Result.Failure<ApiTokenDocument, ApiTokenStoreError>(readFailure)
                );
            }
            var updated = change(_document);
            if (_nextSaveFailure is { } writeFailure)
            {
                _nextSaveFailure = null;
                return Task.FromResult(
                    Result.Failure<ApiTokenDocument, ApiTokenStoreError>(writeFailure)
                );
            }
            _document = updated;
            return Task.FromResult(Result.Success<ApiTokenDocument, ApiTokenStoreError>(_document));
        }
    }

    /// <summary>The next LoadAsync or UpdateAsync returns <see cref="ApiTokenStoreReadFailure"/>.</summary>
    public void FailNextLoadWith(string reason) =>
        _nextLoadFailure = new ApiTokenStoreReadFailure(reason);

    /// <summary>
    /// The next UpdateAsync applies its change, stores nothing and returns
    /// <see cref="ApiTokenStoreWriteFailure"/>.
    /// </summary>
    public void FailNextSaveWith(string reason) =>
        _nextSaveFailure = new ApiTokenStoreWriteFailure(reason);
}
