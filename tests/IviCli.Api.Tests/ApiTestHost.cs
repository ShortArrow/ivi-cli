using System.Net.Http;
using System.Net.Http.Json;
using IviCli.Api.Authentication;
using IviCli.Api.Routing;
using IviCli.Api.WebSockets;
using IviCli.Application.Auth;
using IviCli.Application.Backends;
using IviCli.Application.Configuration;
using IviCli.Application.Devices;
using IviCli.Application.Mock;
using IviCli.Application.Servers;
using IviCli.Application.Session;
using IviCli.Backends.Fake;
using IviCli.Domain.Configuration;
using IviCli.Domain.Mock;
using IviCli.TestKit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace IviCli.Api.Tests;

/// <summary>
/// Spins up the Management API routes over <see cref="TestServer"/>
/// so tests can make real HTTP round-trips without binding a TCP
/// socket. Substitutes the production stores with the TestKit fakes
/// so behaviour is deterministic.
/// </summary>
internal sealed class ApiTestHost : IAsyncDisposable
{
    private readonly IHost _host;

    public ApiTestHost(IHost host, HttpClient client)
    {
        _host = host;
        Client = client;
    }

    public HttpClient Client { get; }

    /// <summary>
    /// Returns the underlying <see cref="TestServer"/> so tests can open
    /// WebSocket connections via <see cref="TestServer.CreateWebSocketClient"/>.
    /// </summary>
    public TestServer Server => _host.GetTestServer();

    public static async Task<ApiTestHost> StartAsync(
        ConfigDocument config,
        FakeBackend? backend = null,
        IEnumerable<MockScenario>? scenarios = null,
        IApiTokenStore? tokenStore = null,
        ApiAuthenticationOptions? authOptions = null,
        PoolConfig? poolConfig = null,
        IviCli.Application.Audit.IAuditLog? auditLog = null,
        FakeConfigStore? configStore = null,
        FakeScenarioStore? scenarioStore = null
    )
    {
        var resolvedAuthOptions = authOptions
            ?? new ApiAuthenticationOptions { IsLoopback = true, AllowAnonymous = true };
        var hostBuilder = new HostBuilder().ConfigureWebHost(web =>
        {
            web.UseTestServer();
            web.ConfigureServices(services =>
            {
                services.AddRouting();
                services.AddSingleton<IConfigStore>(configStore ?? new FakeConfigStore(config));
                services.AddSingleton<ISessionStore>(new FakeSessionStore());
                services.AddSingleton<IScenarioStore>(
                    scenarioStore ?? new FakeScenarioStore(scenarios ?? [])
                );
                services.AddSingleton<IApiTokenStore>(tokenStore ?? new FakeApiTokenStore());
                services.AddSingleton(resolvedAuthOptions);
                services.AddSingleton<IviCli.Application.Audit.IAuditLog>(
                    auditLog ?? IviCli.Application.Audit.NullAuditLog.Instance
                );
                var fake = backend ?? new FakeBackend();
                services.AddSingleton(fake);
                IBackendFactory baseFactory = new FakeBackendFactory(fake);
                if (poolConfig is { Enabled: true })
                {
                    baseFactory = new PoolingBackendFactory(
                        baseFactory,
                        poolConfig,
                        TimeProvider.System
                    );
                }
                services.AddSingleton<IBackendFactory>(baseFactory);
                services.AddSingleton<IDeviceStatusProbe, DefaultDeviceStatusProbe>();
                services.AddSingleton<ListDevicesQueryHandler>();
                services.AddSingleton<StatusDeviceCommandHandler>();
                services.AddSingleton<ListServersQueryHandler>();
                services.AddSingleton<ListScenariosQueryHandler>();
                services.AddSingleton<QueryDeviceCommandHandler>();
                services.AddSingleton<WriteDeviceCommandHandler>();
            });
            web.Configure(app =>
            {
                app.UseWebSockets();
                // Audit middleware (ADR 0043) — outer-most so it observes
                // both authenticated and unauthorized requests.
                app.Use(
                    async (context, next) =>
                    {
                        var sw = System.Diagnostics.Stopwatch.StartNew();
                        await next();
                        sw.Stop();
                        var audit =
                            context.RequestServices.GetService<IviCli.Application.Audit.IAuditLog>();
                        if (audit is not null)
                        {
                            try
                            {
                                await audit.AppendAsync(
                                    new IviCli.Application.Audit.ApiRequest(
                                        DateTimeOffset.UtcNow,
                                        Method: context.Request.Method,
                                        Path: context.Request.Path.Value ?? "",
                                        Status: context.Response.StatusCode,
                                        Subject: null,
                                        LatencyMs: (int)sw.Elapsed.TotalMilliseconds
                                    ),
                                    CancellationToken.None
                                );
                            }
                            catch { }
                        }
                    }
                );
                app.UseApiTokenAuthentication();
                app.UseRouting();
                app.UseEndpoints(endpoints =>
                {
                    endpoints.MapGet("/healthz", () =>
                        Microsoft.AspNetCore.Http.Results.Json(new { status = "ok" })
                    );
                    endpoints.MapDevices();
                    endpoints.MapServers();
                    endpoints.MapScenarios();
                    endpoints.MapVisa();
                    endpoints.MapVisaWebSocket();
                });
            });
        });
        var host = await hostBuilder.StartAsync();
        var client = host.GetTestClient();
        return new ApiTestHost(host, client);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _host.StopAsync();
        _host.Dispose();
    }
}
