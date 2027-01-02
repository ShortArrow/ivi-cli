using System.Diagnostics;
using IviCli.Application.Servers;

namespace IviCli.Infrastructure.Servers;

/// <summary>
/// <see cref="IProcessLiveness"/> that asks the operating system, through
/// <see cref="RecordedProcess"/>. A process that may be the writer but
/// cannot be read counts as running.
/// </summary>
public sealed class OsProcessLiveness(Func<Process, string>? readStart = null) : IProcessLiveness
{
    /// <inheritdoc/>
    public bool IsAlive(ServerProcessEntry entry)
    {
        var lookup = RecordedProcess.Find(entry, readStart);
        (lookup as RunningProcess)?.Process.Dispose();
        return lookup is not EndedProcess;
    }
}
