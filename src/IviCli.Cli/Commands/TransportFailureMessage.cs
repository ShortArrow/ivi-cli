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
        inner is TransportDisconnected { Reason: { } raw }
        && TrimTrailingFiller(raw) is { Length: > 0 } reason
            ? $"error: transport failure during {operation}: {DisplayText.Clip(reason)}."
            : $"error: transport failure during {operation}.";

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
