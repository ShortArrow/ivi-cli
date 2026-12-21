using System.Globalization;
using System.Text;

namespace IviCli.Server;

/// <summary>
/// Shortens request and response text for a trace line and makes it safe to
/// write there. A response is the instrument's data and a block transfer can
/// run to megabytes, so a line keeps the start of the text and says how long
/// the whole was. The text comes from whoever can reach the gateway's port,
/// so control and line separator characters are written as <c>\uXXXX</c>:
/// they cannot start a forged log line or send escape sequences to a terminal.
/// </summary>
internal static class TraceText
{
    /// <summary>Characters kept from the start of a long text.</summary>
    public const int Kept = 200;

    /// <summary>
    /// <paramref name="text"/> with control and line separator characters
    /// escaped; when it is longer than <see cref="Kept"/> characters, only its
    /// first <see cref="Kept"/> characters, followed by the full length.
    /// </summary>
    public static string Clip(string text) =>
        text.Length <= Kept ? Escape(text) : $"{Escape(text[..Kept])}… ({text.Length} chars)";

    private static string Escape(string text)
    {
        if (!text.Any(NeedsEscape))
        {
            return text;
        }
        var builder = new StringBuilder(text.Length + 16);
        foreach (var ch in text)
        {
            if (NeedsEscape(ch))
            {
                builder
                    .Append("\\u")
                    .Append(((int)ch).ToString("X4", CultureInfo.InvariantCulture));
            }
            else
            {
                builder.Append(ch);
            }
        }
        return builder.ToString();
    }

    private static bool NeedsEscape(char ch) => char.IsControl(ch) || ch is '\u2028' or '\u2029';
}
