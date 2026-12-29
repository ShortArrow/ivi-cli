using System.Text;

namespace IviCli.Server.Socket;

/// <summary>
/// Reads UTF-8 lines from a client as <see cref="StreamReader.ReadLineAsync(CancellationToken)"/>
/// does, but refuses a line longer than a maximum. A line is returned as
/// soon as its end has arrived, without waiting for more bytes.
/// </summary>
public sealed class BoundedLineReader
{
    private static readonly byte[] Utf8Preamble = [0xEF, 0xBB, 0xBF];

    private readonly Stream _stream;
    private readonly int _maxChars;
    private readonly Decoder _decoder = new UTF8Encoding(false).GetDecoder();
    private readonly byte[] _bytes = new byte[4096];
    private readonly char[] _buffer = new char[4096 + 1];
    private int _start;
    private int _end;
    private bool _atStart = true;
    private bool _ended;
    private bool _skipLineFeed;

    /// <summary>Reads from <paramref name="stream"/>; lines may hold up to <paramref name="maxChars"/> characters.</summary>
    public BoundedLineReader(Stream stream, int maxChars)
    {
        _stream = stream;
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
            if (_start == _end && !await FillAsync(ct))
            {
                _skipLineFeed = false;
                return line is { Length: > 0 } ? line.ToString() : null;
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

    /// <summary>
    /// Decodes what one read of the stream gave, dropping a UTF-8 byte
    /// order mark at its start as <see cref="StreamReader"/> does; false
    /// at the end of the stream.
    /// </summary>
    private async Task<bool> FillAsync(CancellationToken ct)
    {
        _start = 0;
        _end = 0;
        while (_end == 0)
        {
            if (_ended)
            {
                return false;
            }
            var read = await _stream.ReadAsync(_bytes, ct);
            if (read == 0)
            {
                _ended = true;
                _end = _decoder.GetChars([], _buffer, flush: true);
                continue;
            }
            var bytes = _bytes.AsSpan(0, read);
            if (_atStart)
            {
                _atStart = false;
                if (bytes.StartsWith(Utf8Preamble))
                {
                    bytes = bytes[Utf8Preamble.Length..];
                }
            }
            _end = _decoder.GetChars(bytes, _buffer, flush: false);
        }
        return true;
    }
}
