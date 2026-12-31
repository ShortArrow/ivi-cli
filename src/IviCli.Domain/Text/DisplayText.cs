using System.Buffers;
using System.Globalization;
using System.Text;

namespace IviCli.Domain.Text;

/// <summary>
/// Makes text that came from outside the process, such as an instrument's
/// reply or a peer's error message, safe to write to a terminal or a log
/// line, and short enough to read there.
/// </summary>
/// <remarks>
/// Control characters, format characters (bidi overrides and isolates,
/// zero-width characters), line and paragraph separators and lone surrogates
/// are written as <c>\uXXXX</c>, or <c>\UXXXXXXXX</c> above U+FFFF, so the
/// text cannot move the cursor, send an escape sequence, start a forged line
/// or reorder what is shown. Other characters are kept as they are, and a
/// backslash is not escaped.
/// </remarks>
public static class DisplayText
{
    /// <summary>UTF-16 code units kept from the start of a long text.</summary>
    public const int Kept = 200;

    /// <summary>
    /// <paramref name="text"/> escaped; when it is longer than
    /// <see cref="Kept"/> code units, only its start, never splitting a
    /// surrogate pair, followed by the full length in code units.
    /// </summary>
    public static string Clip(string text)
    {
        if (text.Length <= Kept)
        {
            return Escape(text);
        }
        var cut =
            char.IsHighSurrogate(text[Kept - 1]) && char.IsLowSurrogate(text[Kept])
                ? Kept - 1
                : Kept;
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{Escape(text[..cut])}… ({text.Length} chars)"
        );
    }

    /// <summary>
    /// <see cref="Clip"/> of <paramref name="text"/>, marked as already clipped
    /// so a log sink that clips text values leaves it as it is, and the length
    /// it names stays that of <paramref name="text"/>.
    /// </summary>
    public static ClippedText ClipForLog(string text) => new(Clip(text));

    /// <summary>
    /// <paramref name="text"/> escaped and not shortened, for text whose length
    /// the program controls, such as a log message template.
    /// </summary>
    public static string Escape(string text)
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
            else if (!NeedsEscape(rune))
            {
                builder.Append(rest[..used]);
            }
            else if (rune.IsBmp)
            {
                builder.Append(CultureInfo.InvariantCulture, $"\\u{rune.Value:X4}");
            }
            else
            {
                builder.Append(CultureInfo.InvariantCulture, $"\\U{rune.Value:X8}");
            }
            rest = rest[used..];
        }
        return builder.ToString();
    }

    private static bool NeedsEscape(Rune rune) =>
        Rune.GetUnicodeCategory(rune)
            is UnicodeCategory.Control
                or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator;
}

/// <summary>Text that <see cref="DisplayText.Clip"/> has already made safe and short.</summary>
/// <param name="Shown">The clipped, escaped text.</param>
public sealed record ClippedText(string Shown)
{
    /// <inheritdoc />
    public override string ToString() => Shown;
}
