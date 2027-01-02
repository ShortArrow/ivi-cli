using System.IO.Abstractions;
using IviCli.Application.Audit;
using IviCli.Application.Auth;
using IviCli.Application.Backends;
using IviCli.Application.Capture;
using IviCli.Application.Configuration;
using IviCli.Application.Devices;
using IviCli.Application.Drivers;
using IviCli.Application.Mock;
using IviCli.Application.Servers;
using IviCli.Application.Session;
using IviCli.Infrastructure.Audit;
using IviCli.Infrastructure.Backends;
using IviCli.Infrastructure.Configuration;
using IviCli.Infrastructure.Devices;
using IviCli.Infrastructure.Drivers;
using IviCli.Infrastructure.Mock;
using IviCli.Infrastructure.Servers;
using IviCli.Infrastructure.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IviCli.Infrastructure;

/// <summary>
/// DI registration entry-point for the Infrastructure layer (per ADR 0010 §6).
/// </summary>
public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>
    /// Registers the production <see cref="IFileSystem"/>, the
    /// <see cref="TomlConfigStore"/> bound to <paramref name="configPath"/>,
    /// and the <see cref="JsonSessionStore"/> bound to <paramref name="sessionPath"/>
    /// (a sibling of <paramref name="configPath"/> when <see langword="null"/>).
    /// </summary>
    /// <param name="services">The service collection to mutate.</param>
    /// <param name="configPath">Absolute path to the <c>config.toml</c> file.</param>
    /// <param name="sessionPath">
    /// Absolute path to the <c>session.json</c> file. When <see langword="null"/>
    /// a sibling of <paramref name="configPath"/> is used.
    /// </param>
    /// <returns>The same <paramref name="services"/> for chaining.</returns>
    public static IServiceCollection AddIviCliInfrastructure(
        this IServiceCollection services,
        string configPath,
        string? sessionPath = null
    )
    {
        services.AddSingleton<IFileSystem, FileSystem>();
        services.AddSingleton<ISerialPorts>(sp => new SystemSerialPorts(
            sp.GetRequiredService<IFileSystem>()
        ));
        services.AddSingleton<IConfigStore>(sp => new TomlConfigStore(
            sp.GetRequiredService<IFileSystem>(),
            configPath,
            sp.GetService<ILogger<TomlConfigStore>>()
        ));
        services.AddSingleton<ISessionStore>(sp => new JsonSessionStore(
            sp.GetRequiredService<IFileSystem>(),
            sessionPath ?? SessionPathBeside(configPath)
        ));
        services.AddSingleton<ITrafficWriter>(NullTrafficWriter.Instance);
        services.AddSingleton<INdjsonTrafficReader>(sp => new Capture.NdjsonTrafficReader(
            sp.GetRequiredService<IFileSystem>()
        ));
        return services;
    }

    /// <summary>The session file used with <paramref name="configPath"/> when none is named.</summary>
    public static string SessionPathBeside(string configPath)
    {
        var directory = Path.GetDirectoryName(configPath) ?? ".";
        return Path.Combine(directory, "session.json");
    }

    /// <summary>
    /// Registers the <see cref="IServerProcessRegistry"/> implementation
    /// backed by <see cref="FilePidRegistry"/> rooted at
    /// <paramref name="serverStateDirectory"/>, and the
    /// <see cref="IProcessLiveness"/> that tells whether a recorded process
    /// runs.
    /// </summary>
    public static IServiceCollection AddIviCliServerProcessRegistry(
        this IServiceCollection services,
        string serverStateDirectory
    )
    {
        services.AddSingleton<IServerProcessRegistry>(sp => new FilePidRegistry(
            sp.GetRequiredService<IFileSystem>(),
            serverStateDirectory
        ));
        services.AddSingleton<IProcessLiveness, OsProcessLiveness>();
        return services;
    }

    /// <summary>
    /// Registers <see cref="DefaultBackendFactory"/> as the default
    /// <see cref="IBackendFactory"/>. The caller is responsible for having
    /// already registered at least one <see cref="IIviBackend"/>
    /// implementation (typically <c>AddIviCliBackendsFake()</c> or, in the
    /// future, <c>AddIviCliBackendsLocal()</c>).
    /// </summary>
    public static IServiceCollection AddIviCliBackendFactory(this IServiceCollection services)
    {
        services.AddSingleton<IBackendFactory>(sp =>
        {
            var fallback = sp.GetRequiredService<IIviBackend>();
            return new DefaultBackendFactory(fallback);
        });
        return services;
    }

    /// <summary>
    /// Registers <see cref="TomlScenarioStore"/> as the default
    /// <see cref="IScenarioStore"/>. <paramref name="scenarioDirectory"/>
    /// may be <see langword="null"/> to default to a <c>scenarios/</c>
    /// sibling of the supplied config path.
    /// </summary>
    public static IServiceCollection AddIviCliScenarioStore(
        this IServiceCollection services,
        string configPath,
        string? scenarioDirectory = null
    )
    {
        var directory = scenarioDirectory ?? DeriveDefaultScenarioDirectory(configPath);
        services.AddSingleton<IScenarioStore>(sp => new TomlScenarioStore(
            sp.GetRequiredService<IFileSystem>(),
            directory
        ));
        return services;
    }

    /// <summary>
    /// Registers <c>TomlApiTokenStore</c> as the production
    /// <see cref="IApiTokenStore"/>. <paramref name="tokenPath"/> is the
    /// absolute path to the <c>api-tokens.toml</c> file (typically
    /// resolved via <c>IviPaths.ResolveAuthDirectory()</c>).
    /// </summary>
    public static IServiceCollection AddIviCliApiTokenStore(
        this IServiceCollection services,
        string tokenPath
    )
    {
        services.AddSingleton<IApiTokenStore>(sp => new Auth.TomlApiTokenStore(
            sp.GetRequiredService<IFileSystem>(),
            tokenPath
        ));
        return services;
    }

    /// <summary>
    /// Registers <see cref="NdjsonAuditLog"/> at <paramref name="auditPath"/>
    /// as the production <see cref="IAuditLog"/> (ADR 0043). Pass a
    /// <see cref="NullAuditLog"/> instead when <c>[audit] enabled = false</c>.
    /// </summary>
    public static IServiceCollection AddIviCliAuditLog(
        this IServiceCollection services,
        string auditPath
    )
    {
        services.AddSingleton<IAuditLog>(sp => new NdjsonAuditLog(
            sp.GetRequiredService<IFileSystem>(),
            auditPath
        ));
        return services;
    }

    /// <summary>
    /// Registers <see cref="XmlIviConfigurationStore"/> as the
    /// production <see cref="IIviConfigurationStore"/> (ADR 0045).
    /// The store path defaults to the OS-standard IVI Configuration
    /// Store location (Windows
    /// <c>%PROGRAMDATA%\IVI Foundation\IVI\IviConfigurationStore.xml</c>);
    /// non-Windows hosts resolve to a fixed conventional path so the
    /// subsequent <see cref="IIviConfigurationStore.ListDriversAsync"/>
    /// call surfaces a friendly <see cref="IviConfigurationStoreNotFound"/>
    /// rather than an exception. Tests substitute a different path
    /// via the optional <paramref name="storePath"/> parameter.
    /// </summary>
    public static IServiceCollection AddIviCliIviConfigurationStore(
        this IServiceCollection services,
        string? storePath = null
    )
    {
        var resolved = storePath ?? DeriveDefaultIviStorePath();
        services.AddSingleton<IIviConfigurationStore>(sp => new XmlIviConfigurationStore(
            sp.GetRequiredService<IFileSystem>(),
            resolved
        ));
        return services;
    }

    private static string DeriveDefaultIviStorePath()
    {
        if (OperatingSystem.IsWindows())
        {
            var programData = Environment.GetFolderPath(
                Environment.SpecialFolder.CommonApplicationData
            );
            return Path.Combine(programData, "IVI Foundation", "IVI", "IviConfigurationStore.xml");
        }
        // Non-Windows: the IVI Shared Components are Windows-only; we
        // still return a deterministic path so the "not found" error
        // names a stable location.
        return Path.Combine("/etc", "ivi-foundation", "IviConfigurationStore.xml");
    }

    private static string DeriveDefaultScenarioDirectory(string configPath)
    {
        var directory = Path.GetDirectoryName(configPath) ?? ".";
        return Path.Combine(directory, "scenarios");
    }
}
