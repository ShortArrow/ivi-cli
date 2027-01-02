using System.Diagnostics;

namespace IviCli.TestKit;

/// <summary>
/// A real process that does nothing for a minute, for tests of code that
/// looks up or ends a process. Disposing ends it and waits for the end.
/// </summary>
public sealed class IdleProcess : IDisposable
{
    private readonly Process _process;

    /// <summary>Starts the process.</summary>
    public IdleProcess()
    {
        var start = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("ping", ["-n", "60", "127.0.0.1"])
            : new ProcessStartInfo("sleep", ["60"]);
        start.CreateNoWindow = true;
        start.RedirectStandardOutput = true;
        _process = Process.Start(start)!;
        StartedAt = _process.StartTime;
    }

    /// <summary>The operating system's id of the process.</summary>
    public int Id => _process.Id;

    /// <summary>When the process started.</summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>Whether the process has ended, waiting <paramref name="wait"/> for it.</summary>
    public bool HasEnded(TimeSpan wait) => _process.WaitForExit(wait);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill();
            _process.WaitForExit();
        }
        _process.Dispose();
    }
}
