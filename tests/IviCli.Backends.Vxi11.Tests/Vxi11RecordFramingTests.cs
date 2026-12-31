using System.Globalization;
using IviCli.Backends.Vxi11;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Backends.Vxi11.Tests;

public sealed class Vxi11RecordFramingTests
{
    private const int MaxRecordBytes = (16 * 1024 * 1024) + 4096;

    [Fact]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task A_reply_longer_than_the_cap_is_refused_before_its_payload_is_read()
    {
        using var stream = new MemoryStream(Header(MaxRecordBytes + 1));

        var ex = await Should.ThrowAsync<Vxi11RecordTooLargeException>(() =>
            Vxi11RecordFraming.ReadRecordAsync(stream, TestContext.Current.CancellationToken)
        );

        ex.Message.ShouldContain(MaxRecordBytes.ToString(CultureInfo.InvariantCulture));
        ex.Message.ShouldContain((MaxRecordBytes + 1).ToString(CultureInfo.InvariantCulture));
    }

    [Fact]
    [Spec(Standard.Adr, "0029 §2b")]
    public async Task A_reply_at_the_cap_is_read()
    {
        var length = MaxRecordBytes;
        var bytes = new byte[4 + length];
        Header(length).CopyTo(bytes, 0);
        using var stream = new MemoryStream(bytes);

        var payload = await Vxi11RecordFraming.ReadRecordAsync(
            stream,
            TestContext.Current.CancellationToken
        );

        payload.Length.ShouldBe(length);
    }

    // A record marker with LAST_FRAGMENT set and no payload behind it.
    private static byte[] Header(int length) =>
        [(byte)(0x80 | (length >> 24)), (byte)(length >> 16), (byte)(length >> 8), (byte)length];
}
