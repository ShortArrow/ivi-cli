using System.Text;
using IviCli.Server.Socket;
using Shouldly;

namespace IviCli.Server.Tests;

public sealed class BoundedLineReaderTests
{
    private static BoundedLineReader Over(string text, int maxChars = 16) =>
        new(new StreamReader(new MemoryStream(Encoding.UTF8.GetBytes(text))), maxChars);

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
        var reader = new BoundedLineReader(new StreamReader(pipe.Reader.AsStream()), 16);

        await Should.ThrowAsync<InvalidDataException>(() =>
            reader
                .ReadLineAsync(TestContext.Current.CancellationToken)
                .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken)
        );
    }
}
