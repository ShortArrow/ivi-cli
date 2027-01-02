using IviCli.Application.Backends;
using IviCli.Domain.Text;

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
        NotConnected(inner)
        ?? (
            inner is TransportDisconnected { Reason: { } raw }
            && TrimTrailingFiller(raw) is { Length: > 0 } reason
                ? $"error: transport failure during {operation}: {DisplayText.Clip(reason)}."
                : $"error: transport failure during {operation}."
        );

    /// <summary>
    /// The console line for a device that was not connected because its
    /// simulation could not be read, or null for any other error.
    /// </summary>
    public static string? NotConnected(BackendError inner) =>
        inner is SimulationUnreadable u
            ? $"error: {u.DeviceName.Value} was not connected to {u.Resource.ToCanonical()}: {u.Doubt.Cause}. {u.Doubt.Remedy}."
            : null;

    /// <summary>The exit code for a backend's error.</summary>
    public static int ExitCodeFor(BackendError inner) =>
        inner is SimulationUnreadable
            ? ExitCodeMapper.ConfigurationError
            : ExitCodeMapper.TransportError;

    private static string TrimTrailingFiller(string text)
    {
        var end = text.Length;
        while (end > 0 && (text[end - 1] == '.' || char.IsWhiteSpace(text[end - 1])))
        {
            end--;
        }
        return text[..end];
    }
}
