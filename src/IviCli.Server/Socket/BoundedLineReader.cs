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
    private readonly char[] _buffer = new char[4096];
    private int _start;
    private int _end;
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
        StringBuilder? line = null;
        while (true)
        {
            if (_start == _end)
            {
                _start = 0;
                _end = await _reader.ReadAsync(_buffer.AsMemory(), ct);
                if (_end == 0)
                {
                    _skipLineFeed = false;
                    return line is { Length: > 0 } ? line.ToString() : null;
                }
            }
            if (_skipLineFeed)
            {
                _skipLineFeed = false;
                if (_buffer[_start] == '\n')
                {
                    _start++;
                    continue;
                }
            }
            var pending = _buffer.AsSpan(_start, _end - _start);
            var end = pending.IndexOfAny('\n', '\r');
            var text = end < 0 ? pending : pending[..end];
            if ((line?.Length ?? 0) + text.Length > _maxChars)
            {
                throw new InvalidDataException(
                    $"line exceeds the maximum of {_maxChars} characters"
                );
            }
            if (end < 0)
            {
                (line ??= new StringBuilder()).Append(text);
                _start = _end;
                continue;
            }
            _skipLineFeed = pending[end] == '\r';
            _start += end + 1;
            return line is null ? new string(text) : line.Append(text).ToString();
        }
    }
}
