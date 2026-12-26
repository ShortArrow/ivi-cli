using IviCli.Server.Vxi11;
using Shouldly;

namespace IviCli.Server.Tests;

public sealed class Vxi11RecordFramingTests
{
    [Fact]
    public async Task A_record_longer_than_the_cap_is_refused_before_its_payload_is_read()
    {
        using var stream = new MemoryStream(Header(Vxi11RecordFraming.MaxRecordBytes + 1));

        var ex = await Should.ThrowAsync<InvalidDataException>(() =>
            Vxi11RecordFraming.ReadRecordAsync(stream, TestContext.Current.CancellationToken)
        );

        ex.Message.ShouldContain(
            Vxi11RecordFraming.MaxRecordBytes.ToString(
                System.Globalization.CultureInfo.InvariantCulture
            )
        );
    }

    [Fact]
    public async Task A_record_at_the_cap_is_read()
    {
        var length = Vxi11RecordFraming.MaxRecordBytes;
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
