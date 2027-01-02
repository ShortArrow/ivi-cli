using IviCli.Application.Auth;
using IviCli.Application.Logging;
using IviCli.Domain;
using IviCli.Domain.Auth;

namespace IviCli.Cli.Commands;

/// <summary>Why <c>api start</c> does not start, and the exit code that says so.</summary>
public sealed record ApiStartRefusal(string Message, int ExitCode);

/// <summary>
/// Decides whether <c>api start</c> may listen, and whether a request without
/// a token is let in while the store is empty (ADR 0034 §5, ADR 0036 §4).
/// </summary>
public static class ApiStartGate
{
    /// <summary>Returns whether requests need no token, or the refusal to start.</summary>
    public static Result<bool, ApiStartRefusal> Decide(
        Result<ApiTokenDocument, ApiTokenStoreError> tokens,
        bool isLoopback,
        bool allowAnonymous
    )
    {
        if (tokens is not Result<ApiTokenDocument, ApiTokenStoreError>.Ok { Value: var document })
        {
            var error = ((Result<ApiTokenDocument, ApiTokenStoreError>.Error)tokens).Err;
            return Result.Failure<bool, ApiStartRefusal>(
                new ApiStartRefusal(
                    IviErrorMessages.Render(error),
                    ExitCodeMapper.ConfigurationError
                )
            );
        }
        var configured = !document.Tokens.IsDefaultOrEmpty;
        if (!configured && !isLoopback && !allowAnonymous)
        {
            return Result.Failure<bool, ApiStartRefusal>(
                new ApiStartRefusal(
                    "non-loopback bind requires at least one API token "
                        + "(create one with 'ivicli api token create') "
                        + "or pass --allow-anonymous to opt out (ADR 0036).",
                    ExitCodeMapper.UsageError
                )
            );
        }
        return Result.Success<bool, ApiStartRefusal>(!configured || allowAnonymous);
    }
}
