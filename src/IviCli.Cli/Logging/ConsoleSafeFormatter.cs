using System.Globalization;
using IviCli.Domain.Text;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Parsing;

namespace IviCli.Cli.Logging;

/// <summary>
/// Writes a log event to the console the way <paramref name="inner"/> would,
/// after making it safe for a terminal: the message template and every text
/// value go through <see cref="DisplayText"/>, and the exception is left out.
/// </summary>
/// <remarks>
/// Values can carry text an instrument or a peer sent, and the console is the
/// user's terminal. The exception is not echoed to stdout or stderr (ADR 0014);
/// the file sink keeps it.
/// </remarks>
internal sealed class ConsoleSafeFormatter(ITextFormatter inner) : ITextFormatter
{
    private static readonly MessageTemplateParser Parser = new();

    /// <inheritdoc />
    public void Format(LogEvent logEvent, TextWriter output) =>
        inner.Format(
            new LogEvent(
                logEvent.Timestamp,
                logEvent.Level,
                exception: null,
                Parser.Parse(DisplayText.Escape(logEvent.MessageTemplate.Text)),
                logEvent.Properties.Select(p => new LogEventProperty(p.Key, Clean(p.Value))),
                logEvent.TraceId ?? default,
                logEvent.SpanId ?? default
            ),
            output
        );

    private static LogEventPropertyValue Clean(LogEventPropertyValue value) =>
        value switch
        {
            ScalarValue { Value: ClippedText clipped } => new ScalarValue(
                DisplayText.Escape(clipped.Shown)
            ),
            ScalarValue scalar => Clean(scalar),
            SequenceValue sequence => new SequenceValue(sequence.Elements.Select(Clean)),
            StructureValue structure => new StructureValue(
                structure.Properties.Select(p => new LogEventProperty(p.Name, Clean(p.Value))),
                structure.TypeTag is null ? null : DisplayText.Clip(structure.TypeTag)
            ),
            DictionaryValue dictionary => new DictionaryValue(
                dictionary.Elements.Select(e => new KeyValuePair<
                    ScalarValue,
                    LogEventPropertyValue
                >(Clean(e.Key), Clean(e.Value)))
            ),
            _ => new ScalarValue(DisplayText.Clip(value.ToString())),
        };

    private static ScalarValue Clean(ScalarValue scalar) =>
        scalar.Value
            is null
                or bool
                or byte
                or sbyte
                or short
                or ushort
                or int
                or uint
                or long
                or ulong
                or float
                or double
                or decimal
                or DateTime
                or DateTimeOffset
                or TimeSpan
                or Guid
            ? scalar
            : new ScalarValue(
                DisplayText.Clip(Convert.ToString(scalar.Value, CultureInfo.InvariantCulture) ?? "")
            );
}
