namespace IviCli.Application.Servers;

/// <summary>
/// Port that says whether the process behind a record of the
/// <see cref="IServerProcessRegistry"/> is still running.
/// </summary>
public interface IProcessLiveness
{
    /// <summary>
    /// Whether the process that wrote <paramref name="entry"/> is running.
    /// Another program that was given its id later does not count.
    /// </summary>
    bool IsAlive(ServerProcessEntry entry);
}
