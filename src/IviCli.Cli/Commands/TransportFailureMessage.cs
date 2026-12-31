using System.Buffers;
using System.Globalization;
using System.Text;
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
        inner is TransportDisconnected { Reason: { } raw }
        && TrimTrailingFiller(raw) is { Length: > 0 } reason
            ? $"error: transport failure during {operation}: {Escape(reason)}."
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

    /// <summary>
    /// Writes each control character as <c>\xNN</c>, and each format
    /// character, line or paragraph separator or lone surrogate as
    /// <c>\uNNNN</c>, or <c>\UNNNNNNNN</c> above U+FFFF: the reason can carry
    /// text the remote end sent, which must not move the cursor, start a line
    /// of its own or reorder the text shown.
    /// </summary>
    private static string Escape(string text)
    {
        var builder = new StringBuilder(text.Length);
        var rest = text.AsSpan();
        while (!rest.IsEmpty)
        {
            var status = Rune.DecodeFromUtf16(rest, out var rune, out var used);
            if (status != OperationStatus.Done)
            {
                builder.Append(CultureInfo.InvariantCulture, $"\\u{(int)rest[0]:X4}");
            }
            else if (Rune.IsControl(rune))
            {
                builder.Append(CultureInfo.InvariantCulture, $"\\x{rune.Value:X2}");
            }
            else if (IsInvisibleLayout(rune) && rune.IsBmp)
            {
                builder.Append(CultureInfo.InvariantCulture, $"\\u{rune.Value:X4}");
            }
            else if (IsInvisibleLayout(rune))
            {
                builder.Append(CultureInfo.InvariantCulture, $"\\U{rune.Value:X8}");
            }
            else
            {
                builder.Append(rest[..used]);
            }
            rest = rest[used..];
        }
        return builder.ToString();
    }

    private static bool IsInvisibleLayout(Rune rune) =>
        Rune.GetUnicodeCategory(rune)
            is UnicodeCategory.Format
                or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator;
}
