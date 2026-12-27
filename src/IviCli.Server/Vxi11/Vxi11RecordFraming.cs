using System.Buffers.Binary;

namespace IviCli.Server.Vxi11;

/// <summary>
/// ONC RPC record-marking framing (RFC 1831 §10) over a
/// <see cref="System.IO.Stream"/>. Kept inside the Server layer rather
/// than in <c>IviCli.Domain.Protocols</c> because <c>Stream</c>-level
/// IO is an infrastructure concern; the Domain layer hosts pure byte
/// primitives only.
/// </summary>
public static class Vxi11RecordFraming
{
    /// <summary>
    /// The largest data a peer may send in one call: the gateway
    /// advertises it as <c>maxRecvSize</c> in its create_link reply.
    /// </summary>
    public const int MaxDataBytes = 16 * 1024 * 1024;

    /// <summary>
    /// The longest record <see cref="ReadRecordAsync"/> accepts:
    /// <see cref="MaxDataBytes"/> plus room for the RPC and XDR headers.
    /// </summary>
    public const int MaxRecordBytes = MaxDataBytes + 4096;

    /// <summary>
    /// Reads one record fragment from <paramref name="stream"/> and
    /// returns its payload (without the 4-byte header). v1 expects
    /// every fragment to carry the LAST_FRAGMENT bit; multi-fragment
    /// records are rejected with <see cref="NotSupportedException"/>,
    /// and a record longer than <see cref="MaxRecordBytes"/> with
    /// <see cref="InvalidDataException"/> before its payload is allocated.
    /// </summary>
    public static async Task<byte[]> ReadRecordAsync(Stream stream, CancellationToken ct)
    {
        var header = new byte[4];
        await ReadExactlyAsync(stream, header, ct);
        var marker = BinaryPrimitives.ReadUInt32BigEndian(header);
        const uint LastFragmentBit = 0x80000000u;
        if ((marker & LastFragmentBit) == 0)
        {
            throw new NotSupportedException(
                "ivi-cli VXI-11 gateway requires single-fragment RPC records"
            );
        }
        var length = (int)(marker & 0x7FFFFFFFu);
        if (length > MaxRecordBytes)
        {
            throw new InvalidDataException(
                $"VXI-11 record of {length} bytes exceeds the {MaxRecordBytes}-byte limit"
            );
        }
        var payload = new byte[length];
        if (length > 0)
        {
            await ReadExactlyAsync(stream, payload, ct);
        }
        return payload;
    }

    /// <summary>
    /// Writes <paramref name="payload"/> to <paramref name="stream"/> as a
    /// single fragment with the LAST_FRAGMENT bit set.
    /// </summary>
    public static async Task WriteRecordAsync(Stream stream, byte[] payload, CancellationToken ct)
    {
        var header = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(header, 0x80000000u | (uint)payload.Length);
        await stream.WriteAsync(header, ct);
        if (payload.Length > 0)
        {
            await stream.WriteAsync(payload, ct);
        }
    }

    private static async Task ReadExactlyAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var offset = 0;
        while (offset < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(offset), ct);
            if (read <= 0)
            {
                throw new EndOfStreamException(
                    $"VXI-11 stream closed early at {offset}/{buffer.Length}"
                );
            }
            offset += read;
        }
    }
}
