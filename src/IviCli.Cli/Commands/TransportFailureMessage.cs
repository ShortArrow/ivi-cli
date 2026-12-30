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
            ? $"error: transport failure during {operation}: {Escape(reason.TrimEnd('.'))}."
            : $"error: transport failure during {operation}.";

    /// <summary>
    /// Writes each control character as <c>\xNN</c>: the reason can carry
    /// text the remote end sent, which must not move the cursor or start a
    /// line of its own.
    /// </summary>
    private static string Escape(string text)
    {
        if (!text.Any(char.IsControl))
        {
            return text;
        }
        var builder = new System.Text.StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (char.IsControl(c))
            {
                builder.Append(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"\\x{(int)c:X2}"
                );
            }
            else
            {
                builder.Append(c);
            }
        }
        return builder.ToString();
    }
}
