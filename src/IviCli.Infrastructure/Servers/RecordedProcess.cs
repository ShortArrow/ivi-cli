using System.ComponentModel;
using System.Diagnostics;
using IviCli.Application.Servers;

namespace IviCli.Infrastructure.Servers;

/// <summary>What became of the process that wrote a record.</summary>
public abstract record RecordedProcessLookup;

/// <summary>It has ended. Its id may belong to another program now.</summary>
public sealed record EndedProcess : RecordedProcessLookup;

/// <summary>It is running; the caller disposes <paramref name="Process"/>.</summary>
public sealed record RunningProcess(Process Process) : RecordedProcessLookup;

/// <summary>
/// A process with its id is running that this user may not look at, and its
/// name is that of this program or hidden too, so nobody can tell whether it
/// wrote the record.
/// </summary>
public sealed record InaccessibleProcess : RecordedProcessLookup;

/// <summary>
/// Finds the process that wrote a <see cref="ServerProcessEntry"/>. The
/// system gives the id of an ended process to later programs, so the id alone
/// does not identify it.
/// </summary>
public static class RecordedProcess
{
    /// <summary>
    /// How far a start time may lie after a record that holds no
    /// <see cref="ServerProcessEntry.ProcessStart"/> and still belong to its
    /// writer. Linux derives a start time from the current clock, so setting
    /// the clock moves it.
    /// </summary>
    public static readonly TimeSpan ClockTolerance = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Looks up the process that wrote <paramref name="entry"/>.
    /// <paramref name="readStart"/> replaces <see cref="ProcessStart.Read"/>.
    /// </summary>
    public static RecordedProcessLookup Find(
        ServerProcessEntry entry,
        Func<Process, string>? readStart = null
    )
    {
        Process process;
        try
        {
            process = Process.GetProcessById(entry.ProcessId);
        }
        catch (ArgumentException)
        {
            return new EndedProcess();
        }
        try
        {
            if (!process.HasExited && Wrote(process, entry, readStart ?? ProcessStart.Read))
            {
                return new RunningProcess(process);
            }
        }
        catch (InvalidOperationException)
        {
            // It ended meanwhile.
        }
        catch (Win32Exception) when (MayHaveTheNameOfThisProgram(process))
        {
            process.Dispose();
            return new InaccessibleProcess();
        }
        catch (Win32Exception)
        {
            // Another program, such as a service of the system.
        }
        process.Dispose();
        return new EndedProcess();
    }

    private static bool Wrote(
        Process process,
        ServerProcessEntry entry,
        Func<Process, string> readStart
    ) =>
        entry.ProcessStart is { } recorded
            ? readStart(process) == recorded
            : process.StartTime.ToUniversalTime() <= entry.StartedAt.UtcDateTime + ClockTolerance;

    private static bool MayHaveTheNameOfThisProgram(Process process)
    {
        using var self = Process.GetCurrentProcess();
        try
        {
            return process.ProcessName == self.ProcessName;
        }
        catch (InvalidOperationException)
        {
            // The system hides the name too.
            return true;
        }
    }
}
