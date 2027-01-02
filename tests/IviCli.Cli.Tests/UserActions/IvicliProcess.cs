using System.Diagnostics;
using System.Text;

namespace IviCli.Cli.Tests.UserActions;

/// <summary>
/// Runs the real <c>ivicli</c> built next to the tests as a child process,
/// the way a user runs it, with its configuration, session, scenarios, logs
/// and server state in a directory of its own.
/// </summary>
public sealed class IvicliProcess : IDisposable
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(60);

    private readonly string _home = Directory.CreateTempSubdirectory("ivicli-ua-").FullName;
    private readonly List<Process> _background = [];

    /// <summary>Environment variables every later command gets on top of the isolated ones.</summary>
    public Dictionary<string, string> Environment { get; } = [];

    /// <summary>The file that says which device is bound to which scenario.</summary>
    public string SessionFile => Path.Combine(_home, "config", "session.json");

    /// <summary>The names of the simulated devices, for when the session cannot be read.</summary>
    public string SimulatedDevicesFile => Path.Combine(_home, "config", "session.simulated.txt");

    /// <summary>The file of the scenario <paramref name="name"/>.</summary>
    public string ScenarioFile(string name) =>
        Path.Combine(_home, "config", "scenarios", name + ".toml");

    /// <summary>The result of one command: exit code and the two streams.</summary>
    public sealed record Outcome(int ExitCode, string Stdout, string Stderr);

    /// <summary>Runs <c>ivicli</c> with <paramref name="args"/> and waits for it to exit.</summary>
    public async Task<Outcome> RunAsync(params string[] args)
    {
        using var process = Start(args);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        using var deadline = new CancellationTokenSource(Deadline);
        try
        {
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(
                $"ivicli {string.Join(' ', args)} did not exit within {Deadline}."
            );
        }
        return new Outcome(process.ExitCode, await stdout, await stderr);
    }

    /// <summary>
    /// Starts <c>ivicli</c> with <paramref name="args"/> in the background and
    /// returns once it has logged a stderr line containing
    /// <paramref name="ready"/>; the process is killed on dispose.
    /// </summary>
    /// <exception cref="InvalidOperationException">It exited before that line.</exception>
    public async Task StartAsync(string ready, params string[] args)
    {
        var process = Start(args);
        _background.Add(process);
        _ = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var seen = new StringBuilder();
        using var deadline = new CancellationTokenSource(Deadline);
        while (await process.StandardError.ReadLineAsync(deadline.Token) is { } line)
        {
            if (line.Contains(ready, StringComparison.Ordinal))
            {
                _ = process.StandardError.ReadToEndAsync(CancellationToken.None);
                return;
            }
            seen.AppendLine(line);
        }
        throw new InvalidOperationException(
            $"ivicli {string.Join(' ', args)} exited before it was ready.\n{seen}"
        );
    }

    private Process Start(string[] args)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "ivicli.dll"));
        foreach (var arg in args)
        {
            info.ArgumentList.Add(arg);
        }
        foreach (
            var key in info
                .Environment.Keys.Where(k => k.StartsWith("IVICLI_", StringComparison.Ordinal))
                .ToList()
        )
        {
            info.Environment.Remove(key);
        }
        info.Environment["IVICLI_CONFIG"] = Path.Combine(_home, "config", "config.toml");
        info.Environment["IVICLI_LOG_DIR"] = Path.Combine(_home, "logs");
        info.Environment["IVICLI_SERVER_STATE_DIR"] = Path.Combine(_home, "servers");
        info.Environment["IVICLI_AUTH_DIR"] = Path.Combine(_home, "auth");
        info.Environment["IVICLI_AUDIT_DIR"] = Path.Combine(_home, "audit");
        info.Environment["IVICLI_PLUGINS_DIR"] = Path.Combine(_home, "plugins");
        foreach (var (key, value) in Environment)
        {
            info.Environment[key] = value;
        }
        return Process.Start(info) ?? throw new InvalidOperationException("ivicli did not start.");
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (var process in _background)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit(TimeSpan.FromSeconds(10));
            }
            process.Dispose();
        }
        try
        {
            Directory.Delete(_home, recursive: true);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
