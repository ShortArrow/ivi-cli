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
    /// Writes each control character as <c>\xNN</c> and each format
    /// character or line or paragraph separator as <c>\uNNNN</c>: the reason
    /// can carry text the remote end sent, which must not move the cursor,
    /// start a line of its own or reorder the text shown.
    /// </summary>
    private static string Escape(string text)
    {
        if (!text.Any(NeedsEscape))
        {
            return text;
        }
        var builder = new System.Text.StringBuilder(text.Length + 8);
        foreach (var c in text)
        {
            if (!NeedsEscape(c))
            {
                builder.Append(c);
            }
            else if (char.IsControl(c))
            {
                builder.Append(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"\\x{(int)c:X2}"
                );
            }
            else
            {
                builder.Append(
                    System.Globalization.CultureInfo.InvariantCulture,
                    $"\\u{(int)c:X4}"
                );
            }
        }
        return builder.ToString();
    }

    private static bool NeedsEscape(char c) =>
        char.IsControl(c)
        || char.GetUnicodeCategory(c)
            is System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator
                or System.Globalization.UnicodeCategory.ParagraphSeparator;
}
