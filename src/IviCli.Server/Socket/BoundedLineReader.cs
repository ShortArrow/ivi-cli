using System.Text;

namespace IviCli.Server.Socket;

/// <summary>
/// Reads lines from a client as <see cref="StreamReader.ReadLineAsync(CancellationToken)"/>
/// does, but refuses a line longer than a maximum.
/// </summary>
public sealed class BoundedLineReader
{
    private readonly StreamReader _reader;
    private readonly int _maxChars;
    private bool _skipLineFeed;

    /// <summary>Wraps <paramref name="reader"/>; lines may hold up to <paramref name="maxChars"/> characters.</summary>
    public BoundedLineReader(StreamReader reader, int maxChars)
    {
        _reader = reader;
        _maxChars = maxChars;
    }

    /// <summary>
    /// Returns the next line without its end (<c>\n</c>, <c>\r</c> or
    /// <c>\r\n</c>), or <see langword="null"/> at the end of the stream.
    /// Throws <see cref="InvalidDataException"/> once a line passes the
    /// maximum, without waiting for its end.
    /// </summary>
    public async Task<string?> ReadLineAsync(CancellationToken ct)
    {
        var line = new StringBuilder();
        var one = new char[1];
        while (true)
        {
            if (await _reader.ReadAsync(one.AsMemory(), ct) == 0)
            {
                _skipLineFeed = false;
                return line.Length > 0 ? line.ToString() : null;
            }
            var c = one[0];
            if (_skipLineFeed)
            {
                _skipLineFeed = false;
                if (c == '\n')
                {
                    continue;
                }
            }
            if (c == '\n')
            {
                return line.ToString();
            }
            if (c == '\r')
            {
                _skipLineFeed = true;
                return line.ToString();
            }
            if (line.Length == _maxChars)
            {
                throw new InvalidDataException(
                    $"line exceeds the maximum of {_maxChars} characters"
                );
            }
            line.Append(c);
        }
    }
}
