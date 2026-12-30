using IviCli.Application.Backends;

namespace IviCli.Cli.Commands;

/// <summary>
/// Phrases a transport failure for the person who ran the command: when the
/// backend gave a reason for a lost connection, such as a reply larger than
/// the backend accepts, the line carries it, so the user can tell that from
/// a dead cable.
/// </summary>
public static class TransportFailureMessage
{
    /// <summary>Returns the console line for a failed operation.</summary>
    /// <param name="operation">The operation, such as <c>query</c>.</param>
    /// <param name="inner">The backend's error.</param>
    public static string For(string operation, BackendError inner) =>
        inner is TransportDisconnected { Reason: { Length: > 0 } reason }
            ? $"error: transport failure during {operation}: {reason.TrimEnd('.')}."
            : $"error: transport failure during {operation}.";
}
