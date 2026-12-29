using System.Text;
using IviCli.Server.Socket;
using Shouldly;

namespace IviCli.Server.Tests;

public sealed class BoundedLineReaderTests
{
    private static BoundedLineReader Over(string text, int maxChars = 16) =>
        new(new MemoryStream(Encoding.UTF8.GetBytes(text)), maxChars);

    [Fact]
    public async Task Lines_end_at_LF_CR_or_CRLF_as_StreamReader_ends_them()
    {
        var reader = Over("a\nb\r\nc\rd\n\ne");
        var ct = TestContext.Current.CancellationToken;

        var lines = new List<string?>();
        for (var i = 0; i < 7; i++)
        {
            lines.Add(await reader.ReadLineAsync(ct));
        }

        lines.ShouldBe(["a", "b", "c", "d", "", "e", null]);
    }

    [Fact]
    public async Task A_line_at_the_maximum_is_read()
    {
        var line = new string('x', 16);

        (await Over(line + "\n").ReadLineAsync(TestContext.Current.CancellationToken)).ShouldBe(
            line
        );
    }

    [Fact]
    public async Task A_line_over_the_maximum_is_refused()
    {
        var reader = Over(new string('x', 17) + "\n");

        await Should.ThrowAsync<InvalidDataException>(() =>
            reader.ReadLineAsync(TestContext.Current.CancellationToken)
        );
    }

    [Fact]
    public async Task A_line_with_no_end_over_the_maximum_is_refused_without_waiting_for_the_end()
    {
        var pipe = new System.IO.Pipelines.Pipe();
        await pipe.Writer.WriteAsync(
            Encoding.UTF8.GetBytes(new string('x', 17)),
            TestContext.Current.CancellationToken
        );
        var reader = new BoundedLineReader(pipe.Reader.AsStream(), 16);

        await Should.ThrowAsync<InvalidDataException>(() =>
            reader
                .ReadLineAsync(TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)
        );
    }

    [Theory]
    [InlineData(4094)]
    [InlineData(4095)]
    [InlineData(4096)]
    public async Task A_CRLF_on_any_side_of_a_read_boundary_ends_one_line(int before)
    {
        var first = new string('a', before);
        var reader = Over(first + "\r\nb\r\nc", maxChars: 10_000);
        var ct = TestContext.Current.CancellationToken;

        (await reader.ReadLineAsync(ct)).ShouldBe(first);
        (await reader.ReadLineAsync(ct)).ShouldBe("b");
        (await reader.ReadLineAsync(ct)).ShouldBe("c");
        (await reader.ReadLineAsync(ct)).ShouldBeNull();
    }

    [Fact]
    public async Task A_line_longer_than_one_read_is_held_to_the_maximum()
    {
        var ct = TestContext.Current.CancellationToken;
        var atMax = new string('x', 10_000);

        (await Over(atMax + "\n", maxChars: 10_000).ReadLineAsync(ct)).ShouldBe(atMax);
        await Should.ThrowAsync<InvalidDataException>(() =>
            Over(atMax + "x\n", maxChars: 10_000).ReadLineAsync(ct)
        );
    }

    [Theory]
    [InlineData(16)]
    [InlineData(1023)]
    [InlineData(1024)]
    [InlineData(1025)]
    [InlineData(2048)]
    [InlineData(3072)]
    [InlineData(4096)]
    [InlineData(5120)]
    public async Task A_complete_line_is_returned_while_the_client_waits_for_its_answer(
        int bytesWithNewline
    )
    {
        var ct = TestContext.Current.CancellationToken;
        var pipe = new System.IO.Pipelines.Pipe();
        var line = new string('x', bytesWithNewline - 1);
        await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(line + "\n"), ct);
        var reader = new BoundedLineReader(pipe.Reader.AsStream(), 16 * 1024 * 1024);

        (await reader.ReadLineAsync(ct).WaitAsync(TimeSpan.FromSeconds(5), ct)).ShouldBe(line);
    }

    public static TheoryData<string> EdgeInputs()
    {
        var data = new TheoryData<string>();
        string[] ends = ["\n", "\r", "\r\n", "\r\r\n", "\n\r", "\n\n", "\r\n\r\n"];
        string[] fills = ["a", "é", "あ", "😀"];
        foreach (var edge in new[] { 1024, 4096, 8192 })
        {
            foreach (var fill in fills)
            {
                foreach (var end in ends)
                {
                    for (var shift = -3; shift <= 3; shift++)
                    {
                        var head = string.Concat(Enumerable.Repeat(fill, edge + shift));
                        data.Add(head[..(edge + shift)] + end + "tail");
                    }
                }
            }
        }
        data.Add("\uFEFFfirst\nsecond");
        data.Add("\xC3");
        return data;
    }

    [Theory]
    [MemberData(nameof(EdgeInputs))]
    public async Task Lines_across_read_edges_match_StreamReader(string text)
    {
        var ct = TestContext.Current.CancellationToken;
        var bytes = text == "\xC3" ? [0x61, 0xC3] : Encoding.UTF8.GetBytes(text);
        if (text.StartsWith('\uFEFF'))
        {
            bytes = [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text[1..])];
        }
        var expected = new List<string?>();
        using (var plain = new StreamReader(new MemoryStream(bytes), Encoding.UTF8))
        {
            string? next;
            do
            {
                next = await plain.ReadLineAsync(ct);
                expected.Add(next);
            } while (next is not null);
        }
        var reader = new BoundedLineReader(new MemoryStream(bytes), 1 << 20);

        var actual = new List<string?>();
        foreach (var _ in expected)
        {
            actual.Add(await reader.ReadLineAsync(ct));
        }

        actual.ShouldBe(expected);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(9)]
    [InlineData(4096)]
    public async Task A_byte_order_mark_is_dropped_only_at_the_start_of_the_stream(int bytesPerRead)
    {
        var ct = TestContext.Current.CancellationToken;
        byte[] bytes = [0xEF, 0xBB, 0xBF, .. "first\n\uFEFFsecond\n"u8.ToArray()];
        var reader = new BoundedLineReader(new Trickle(bytes, bytesPerRead), 100);

        (await reader.ReadLineAsync(ct)).ShouldBe("first");
        (await reader.ReadLineAsync(ct)).ShouldBe("\uFEFFsecond");
        (await reader.ReadLineAsync(ct)).ShouldBeNull();
    }

    [Theory]
    [InlineData(new byte[] { 0xEF, 0xBB })]
    [InlineData(new byte[] { 0xEF, 0x61 })]
    [InlineData(new byte[] { 0x61, 0xEF, 0xBB, 0xBF })]
    public async Task Bytes_that_only_begin_a_byte_order_mark_are_read_as_StreamReader_reads_them(
        byte[] bytes
    )
    {
        var ct = TestContext.Current.CancellationToken;
        using var plain = new StreamReader(new MemoryStream(bytes), Encoding.UTF8);
        var expected = await plain.ReadLineAsync(ct);

        (await new BoundedLineReader(new Trickle(bytes, 1), 100).ReadLineAsync(ct)).ShouldBe(
            expected
        );
    }

    /// <summary>A stream that hands out at most <c>bytesPerRead</c> bytes per read.</summary>
    private sealed class Trickle(byte[] bytes, int bytesPerRead) : MemoryStream(bytes)
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, Math.Min(count, bytesPerRead));

        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default
        ) => base.ReadAsync(buffer[..Math.Min(buffer.Length, bytesPerRead)], cancellationToken);
    }
}
