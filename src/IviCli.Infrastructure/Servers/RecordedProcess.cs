using System.ComponentModel;
using System.Diagnostics;
using IviCli.Application.Servers;

namespace IviCli.Infrastructure.Servers;

/// <summary>
/// Finds the process that wrote a <see cref="ServerProcessEntry"/>. The
/// system gives the id of an ended process to later programs, so the id alone
/// does not identify it: a process that started after the record was written
/// is another program.
/// </summary>
public static class RecordedProcess
{
    /// <summary>
    /// How far a start time may lie after the record and still belong to its
    /// writer. Linux derives a start time from the time since boot, so
    /// setting the clock moves it.
    /// </summary>
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(1);

    /// <summary>
    /// The running process that wrote <paramref name="entry"/>, for the
    /// caller to dispose, or <see langword="null"/> when it has ended.
    /// </summary>
    public static Process? Find(ServerProcessEntry entry)
    {
        Process process;
        try
        {
            process = Process.GetProcessById(entry.ProcessId);
        }
        catch (ArgumentException)
        {
            return null;
        }
        if (WroteTheRecord(process, entry))
        {
            return process;
        }
        process.Dispose();
        return null;
    }

    private static bool WroteTheRecord(Process process, ServerProcessEntry entry)
    {
        try
        {
            return !process.HasExited
                && process.StartTime.ToUniversalTime()
                    <= entry.StartedAt.UtcDateTime + ClockTolerance;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // It ended meanwhile, or it belongs to a user whose processes
            // this one may not look at.
            return false;
        }
    }
}
