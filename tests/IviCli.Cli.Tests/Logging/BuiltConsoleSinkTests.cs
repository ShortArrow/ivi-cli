using IviCli.Cli.Logging;
using IviCli.Domain.Text;
using Serilog.Events;
using Shouldly;

namespace IviCli.Cli.Tests.Logging;

/// <summary>The stderr sink of the logger <see cref="SerilogConfiguration.Build"/> makes.</summary>
[Collection(ConsoleRedirection.Name)]
public sealed class BuiltConsoleSinkTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("ivicli-log-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_built_logger_writes_stderr_escaped_with_no_exception(bool json)
    {
        var stderr = new StringWriter();
        var saved = Console.Error;
        Console.SetError(stderr);
        try
        {
            var logger = SerilogConfiguration.Build(
                new SerilogConfiguration.Options(
                    LogEventLevel.Debug,
                    LogEventLevel.Debug,
                    json,
                    Path.Combine(_directory, "ivi-cli-.log")
                )
            );
            logger.Error(
                new InvalidOperationException("stack-marker"),
                "transport disconnected: {Reason} {Request}",
                "x\u001b[2J\r\nerror: forged",
                DisplayText.ClipForLog(new string('a', 5000))
            );
            ((IDisposable)logger).Dispose();
        }
        finally
        {
            Console.SetError(saved);
        }

        var line = stderr.ToString();
        line.ShouldContain("u001B[2J");
        line.ShouldNotContain("\u001b");
        line.ShouldNotContain("stack-marker");
        line.ShouldContain("(5000 chars)");
    }
}
