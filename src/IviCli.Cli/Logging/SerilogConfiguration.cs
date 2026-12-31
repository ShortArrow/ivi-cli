using IviCli.Cli.Paths;
using IviCli.Domain.Text;
using Serilog;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Compact;
using Serilog.Formatting.Display;

namespace IviCli.Cli.Logging;

/// <summary>
/// Builds the Serilog logger per ADR 0011: stderr console sink (human or
/// JSON) plus a rolling JSON file sink in the per-OS state directory.
/// </summary>
public static class SerilogConfiguration
{
    /// <summary>Options controlling sink levels and formats.</summary>
    public sealed record Options(
        LogEventLevel MinimumLevel,
        LogEventLevel ConsoleMinimumLevel,
        bool ConsoleJsonFormat,
        string? LogFileOverride
    );

    /// <summary>Builds a Serilog logger from <paramref name="options"/>.</summary>
    public static Serilog.ILogger Build(Options options)
    {
        var logFilePath = options.LogFileOverride
            ?? Path.Combine(IviPaths.ResolveLogDirectory(), "ivi-cli-.log");

        var directory = Path.GetDirectoryName(logFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var config = KeepClippedText(new LoggerConfiguration())
            .MinimumLevel.Is(options.MinimumLevel)
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .MinimumLevel.Override("System.Net", LogEventLevel.Warning)
            .MinimumLevel.Override("Ivi.Visa", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                new CompactJsonFormatter(),
                logFilePath,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 30,
                fileSizeLimitBytes: 100L * 1024 * 1024,
                rollOnFileSizeLimit: true,
                shared: false
            );

        config = config.WriteTo.Console(
            ConsoleFormatter(options.ConsoleJsonFormat),
            restrictedToMinimumLevel: options.ConsoleMinimumLevel,
            standardErrorFromLevel: LogEventLevel.Verbose
        );

        return config.CreateLogger();
    }

    /// <summary>
    /// Keeps a <see cref="ClippedText"/> value as itself in a log event, so the
    /// console formatter can tell it was clipped already and does not clip it
    /// again.
    /// </summary>
    public static LoggerConfiguration KeepClippedText(LoggerConfiguration config) =>
        config.Destructure.AsScalar<ClippedText>();

    /// <summary>
    /// The formatter of the stderr console sink: escaped and clipped text, and
    /// no exception (ADR 0011 §12).
    /// </summary>
    /// <param name="json">Whether the console writes compact JSON.</param>
    public static ITextFormatter ConsoleFormatter(bool json) =>
        new ConsoleSafeFormatter(
            json
                ? new CompactJsonFormatter()
                : new MessageTemplateTextFormatter(
                    "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}",
                    System.Globalization.CultureInfo.InvariantCulture
                )
        );

    /// <summary>
    /// Maps the project's <see cref="Domain.LogSeverity"/> to Serilog /
    /// MEL <see cref="LogEventLevel"/>.
    /// </summary>
    public static LogEventLevel ToLogEventLevel(Domain.LogSeverity severity) =>
        severity switch
        {
            Domain.LogSeverity.Trace => LogEventLevel.Verbose,
            Domain.LogSeverity.Debug => LogEventLevel.Debug,
            Domain.LogSeverity.Information => LogEventLevel.Information,
            Domain.LogSeverity.Warning => LogEventLevel.Warning,
            Domain.LogSeverity.Error => LogEventLevel.Error,
            Domain.LogSeverity.Critical => LogEventLevel.Fatal,
            _ => LogEventLevel.Information,
        };
}
