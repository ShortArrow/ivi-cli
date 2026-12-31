using IviCli.Application.Servers;

namespace IviCli.Infrastructure.Servers;

/// <summary>
/// <see cref="IProcessLiveness"/> that asks the operating system, through
/// <see cref="RecordedProcess"/>.
/// </summary>
public sealed class OsProcessLiveness : IProcessLiveness
{
    /// <inheritdoc/>
    public bool IsAlive(ServerProcessEntry entry)
    {
        using var process = RecordedProcess.Find(entry);
        return process is not null;
    }
}
