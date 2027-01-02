using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace IviCli.Infrastructure.Servers;

/// <summary>
/// The moment a process started, as a text that stays the same while the
/// process runs. Together with the id it identifies the process.
/// </summary>
public static class ProcessStart
{
    private const int StartTimeAfterName = 19;

    /// <summary>
    /// Reads the start of <paramref name="process"/>. On Linux it is counted
    /// in clock ticks since the boot it names, because
    /// <see cref="Process.StartTime"/> is derived there from the current
    /// clock and moves when the clock is set.
    /// </summary>
    /// <exception cref="InvalidOperationException">The process has ended.</exception>
    /// <exception cref="Win32Exception">This user may not read it.</exception>
    public static string Read(Process process) =>
        OperatingSystem.IsLinux()
            ? ReadLinux(process.Id)
            : process.StartTime.ToUniversalTime().Ticks.ToString(CultureInfo.InvariantCulture);

    /// <summary>
    /// Reads the start from <c>/proc</c>; <paramref name="readFile"/> replaces
    /// <see cref="File.ReadAllText(string)"/>. Linux can be set to refuse or
    /// to hide the files of another user's processes.
    /// </summary>
    /// <inheritdoc cref="Read" path="/exception"/>
    public static string ReadLinux(int processId, Func<string, string>? readFile = null)
    {
        readFile ??= File.ReadAllText;
        try
        {
            var stat = readFile($"/proc/{processId}/stat");
            // The name stands in parentheses and may hold spaces.
            var fields = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
            var boot = readFile("/proc/sys/kernel/random/boot_id").Trim();
            return $"{fields[StartTimeAfterName]}@{boot}";
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new Win32Exception($"process {processId} may not be read", ex);
        }
        catch (IOException ex) when (IsRunning(processId))
        {
            throw new Win32Exception($"process {processId} is hidden", ex);
        }
        catch (IOException ex)
        {
            throw new InvalidOperationException($"process {processId} has ended", ex);
        }
    }

    private static bool IsRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
