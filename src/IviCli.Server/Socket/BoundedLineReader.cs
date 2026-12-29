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
    private readonly char[] _buffer = new char[4096 + 4];
    private int _start;
    private int _end;
    private readonly byte[] _head = new byte[3];
    private int _headLength;
    private bool _headChecked;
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
    /// order mark at the start of the stream, even one split across
    /// reads, as <see cref="StreamReader"/> does; false at the end of the
    /// stream.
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
                _end = DecodeHead();
                _end += _decoder.GetChars([], _buffer.AsSpan(_end), flush: true);
                continue;
            }
            var bytes = _bytes.AsSpan(0, read);
            if (!_headChecked)
            {
                var take = Math.Min(_head.Length - _headLength, bytes.Length);
                bytes[..take].CopyTo(_head.AsSpan(_headLength));
                _headLength += take;
                bytes = bytes[take..];
                var head = _head.AsSpan(0, _headLength);
                if (_headLength < _head.Length && Utf8Preamble.AsSpan().StartsWith(head))
                {
                    continue;
                }
                _end = head.SequenceEqual(Utf8Preamble) ? 0 : DecodeHead();
                _headChecked = true;
            }
            _end += _decoder.GetChars(bytes, _buffer.AsSpan(_end), flush: false);
        }
        return true;
    }

    /// <summary>
    /// Decodes the first bytes held back to see whether they are a byte
    /// order mark, once it is known that they are not.
    /// </summary>
    private int DecodeHead()
    {
        if (_headChecked)
        {
            return 0;
        }
        _headChecked = true;
        return _decoder.GetChars(_head.AsSpan(0, _headLength), _buffer, flush: false);
    }
}
