using IviCli.Cli.Logging;
using Serilog.Events;
using Serilog.Parsing;
using Shouldly;

namespace IviCli.Cli.Tests.Logging;

public sealed class ConsoleLogLineTests
{
    private const string Hostile =
        "x\u001b[2J\u001b]0;t\u0007\r\nerror: forged\u0000\u0085\u009b\u2028\u2029\u202e\u2066";

    private const string Shown =
        "x\\u001B[2J\\u001B]0;t\\u0007\\u000D\\u000Aerror: forged\\u0000\\u0085\\u009B\\u2028\\u2029\\u202E\\u2066";

    private static LogEvent Event(
        string template,
        Exception? exception,
        params (string, object)[] properties
    ) =>
        new(
            new DateTimeOffset(2026, 12, 31, 1, 2, 3, TimeSpan.Zero),
            LogEventLevel.Error,
            exception,
            new MessageTemplateParser().Parse(template),
            properties.Select(p => new LogEventProperty(p.Item1, new ScalarValue(p.Item2)))
        );

    private static string Render(bool json, LogEvent e)
    {
        using var output = new StringWriter();
        SerilogConfiguration.ConsoleFormatter(json).Format(e, output);
        return output.ToString();
    }

    private static void ShouldHaveNoRawControls(string line)
    {
        var body = line.TrimEnd('\n').TrimEnd('\r');
        foreach (var rune in body.EnumerateRunes())
        {
            System
                .Text.Rune.GetUnicodeCategory(rune)
                .ShouldNotBeOneOf(
                    System.Globalization.UnicodeCategory.Control,
                    System.Globalization.UnicodeCategory.Format,
                    System.Globalization.UnicodeCategory.LineSeparator,
                    System.Globalization.UnicodeCategory.ParagraphSeparator,
                    System.Globalization.UnicodeCategory.Surrogate
                );
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_hostile_reason_is_escaped_on_the_console(bool json)
    {
        var line = Render(
            json,
            Event("transport disconnected: {Reason}", null, ("Reason", Hostile))
        );

        ShouldHaveNoRawControls(line);
        line.ShouldContain(json ? Shown.Replace("\\", "\\\\") : Shown);
    }

    [Fact]
    public void The_text_line_shows_the_escaped_reason_in_place()
    {
        Render(false, Event("transport disconnected: {Reason}", null, ("Reason", Hostile)))
            .ShouldBe($"[01:02:03 ERR] transport disconnected: {Shown}{Environment.NewLine}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Raw_text_in_the_template_is_escaped(bool json)
    {
        var line = Render(json, Event("failed: " + Hostile, null));

        ShouldHaveNoRawControls(line);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_exception_is_not_echoed_to_the_console(bool json)
    {
        var line = Render(
            json,
            Event("open failed", new InvalidOperationException("secret\u001b[2J host 10.0.0.1"))
        );

        line.ShouldNotContain("secret");
        line.ShouldNotContain("InvalidOperationException");
        ShouldHaveNoRawControls(line);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_long_value_is_clipped_with_its_length(bool json)
    {
        var line = Render(
            json,
            Event(
                "transport disconnected: {Reason}",
                null,
                ("Reason", new string('\u001b', 1024 * 1024))
            )
        );

        line.Length.ShouldBeLessThan(2000);
        line.ShouldContain("(1048576 chars)");
    }

    [Fact]
    public void The_json_line_keeps_the_trace_and_span_ids()
    {
        var trace = System.Diagnostics.ActivityTraceId.CreateRandom();
        var span = System.Diagnostics.ActivitySpanId.CreateRandom();
        var e = new LogEvent(
            DateTimeOffset.UnixEpoch,
            LogEventLevel.Error,
            null,
            new MessageTemplateParser().Parse("x"),
            [],
            trace,
            span
        );

        var line = Render(true, e);

        line.ShouldContain($"\"@tr\":\"{trace.ToHexString()}\"");
        line.ShouldContain($"\"@sp\":\"{span.ToHexString()}\"");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Text_already_clipped_for_the_log_is_not_clipped_again(bool json)
    {
        var e = new LogEvent(
            DateTimeOffset.UnixEpoch,
            LogEventLevel.Debug,
            null,
            new MessageTemplateParser().Parse("query {Request}"),
            [
                new LogEventProperty(
                    "Request",
                    new ScalarValue(
                        IviCli.Domain.Text.DisplayText.ClipForLog(new string('\u001b', 5000))
                    )
                ),
            ]
        );

        var line = Render(json, e);

        line.ShouldContain("(5000 chars)");
        line.ShouldNotContain("(1220 chars)");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_gateway_trace_logged_through_the_logger_keeps_its_full_length(bool json)
    {
        using var output = new StringWriter();
        using var serilog = SerilogConfiguration
            .KeepClippedText(new Serilog.LoggerConfiguration())
            .MinimumLevel.Debug()
            .WriteTo.Sink(new FormattingSink(SerilogConfiguration.ConsoleFormatter(json), output))
            .CreateLogger();
        using var factory = new Serilog.Extensions.Logging.SerilogLoggerFactory(serilog);
#pragma warning disable CA1848, CA1873 // logs the way the gateway does, through the extension method
        Microsoft.Extensions.Logging.LoggerExtensions.LogDebug(
            factory.CreateLogger("gateway"),
            "query {Request}",
            IviCli.Domain.Text.DisplayText.ClipForLog(new string('\u001b', 5000))
        );
#pragma warning restore CA1848, CA1873
        serilog.Dispose();

        output.ToString().ShouldContain("(5000 chars)");
    }

    [Fact]
    public void Ordinary_text_and_numbers_are_kept()
    {
        Render(
                false,
                Event(
                    "{Bytes} bytes from {Name}",
                    null,
                    ("Bytes", 16777217),
                    ("Name", "温度計 \U0001F600")
                )
            )
            .ShouldBe($"[01:02:03 ERR] 16777217 bytes from 温度計 \U0001F600{Environment.NewLine}");
    }

    private sealed class FormattingSink(
        Serilog.Formatting.ITextFormatter formatter,
        TextWriter output
    ) : Serilog.Core.ILogEventSink
    {
        public void Emit(LogEvent logEvent) => formatter.Format(logEvent, output);
    }
}
