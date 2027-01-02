using IviCli.Application.Logging;
using IviCli.Application.Session;
using IviCli.Cli.Paths;
using IviCli.Infrastructure;

namespace IviCli.Cli.Commands;

/// <summary>Says which session file could not be read and how to put it right.</summary>
public static class SessionFailureMessage
{
    /// <summary>The session file this process uses.</summary>
    public static string Path =>
        InfrastructureServiceCollectionExtensions.SessionPathBeside(IviPaths.ResolveConfigPath());

    /// <summary>Returns the sentences that follow the statement of the failure.</summary>
    public static string For(SessionStoreError error) =>
        $"{IviErrorMessages.Render(error).TrimEnd('.')}. Repair that file, make it readable for this account, or delete it, which clears every scenario binding and the current device";
}
