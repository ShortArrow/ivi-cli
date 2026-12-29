using System.Net;
using System.Net.Sockets;
using System.Text;
using IviCli.Application.Backends;
using IviCli.Application.Logging;
using IviCli.Application.Servers;
using IviCli.Domain;
using IviCli.Domain.Configuration;
using IviCli.Domain.Devices;
using IviCli.Domain.Scpi;
using IviCli.Domain.Servers;
using Microsoft.Extensions.Logging;

namespace IviCli.Server.Socket;

/// <summary>
/// Raw TCP SOCKET gateway: line-based SCPI (PRD §7.4 / ADR 0007).
/// Reads <c>\n</c>-terminated SCPI lines from the client, dispatches each
/// to the bound device's <see cref="IIviBackend"/>, and writes responses
/// back as <c>\n</c>-terminated lines. A line is a query when
/// <see cref="ScpiMessage.IsQuery(string)"/> says so, and a write otherwise.
/// </summary>
public sealed class SocketGatewayServer : IGatewayServer
{
    /// <summary>
    /// The longest line a client may send, in characters; a longer one
    /// ends the connection. Matches the 16 MiB the VXI-11 and HiSLIP
    /// gateways accept per message.
    /// </summary>
    public const int MaxLineChars = 16 * 1024 * 1024;

    private readonly IBackendFactory _backendFactory;
    private readonly IScenarioBindingRefresher _refresher;
    private readonly ILogger<SocketGatewayServer> _logger;

    /// <summary>Creates a new server.</summary>
    public SocketGatewayServer(
        IBackendFactory backendFactory,
        ILogger<SocketGatewayServer> logger,
        IScenarioBindingRefresher? refresher = null
    )
    {
        _backendFactory = backendFactory;
        _logger = logger;
        _refresher = refresher ?? NullScenarioBindingRefresher.Instance;
    }

    /// <inheritdoc/>
    public ServerType SupportedType => ServerType.Socket;

    /// <inheritdoc/>
    public async Task<Result<Unit, GatewayServerError>> RunAsync(
        Domain.Servers.Server server,
        ConfigDocument config,
        CancellationToken ct
    )
    {
        if (!IPAddress.TryParse(server.Bind.Value, out var bindAddr))
        {
            bindAddr = IPAddress.Loopback;
        }
        var listener = new TcpListener(bindAddr, server.Port.Value);
        try
        {
            listener.Start();
        }
        catch (SocketException ex)
        {
            return Result.Failure<Unit, GatewayServerError>(
                new GatewayBindFailure(server.Bind, server.Port, ex.Message, ex)
            );
        }

        // Resolve the single SOCKET route + device upfront. The SOCKET
        // protocol exposes one endpoint per server (the bound port).
        var route = FindSocketRoute(server, config);
        Domain.Devices.Device? targetDevice = null;
        if (route is not null)
        {
            targetDevice = config.FindDevice(route.DeviceName);
        }

        _logger.LogInformation(
            "SOCKET gateway listening on {Bind}:{Port} (server {Name}, route {Endpoint} -> {Device})",
            server.Bind.Value,
            server.Port.Value,
            server.Name.Value,
            route?.Endpoint.Value ?? "(none)",
            route?.DeviceName.Value ?? "(none)"
        );

        try
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }

                // ADR 0015 §3: fire-and-forget per connection; the handler
                // catches everything and logs internally.
                _ = HandleConnectionAsync(client, route, targetDevice, ct);
            }
        }
        finally
        {
            listener.Stop();
        }

        _logger.LogInformation("SOCKET gateway stopped (server {Name})", server.Name.Value);
        return Result.Success<Unit, GatewayServerError>(Unit.Value);
    }

    private static Route? FindSocketRoute(Domain.Servers.Server server, ConfigDocument config)
    {
        var endpointKey = server.Port.Value.ToString(
            System.Globalization.CultureInfo.InvariantCulture
        );
        foreach (var r in config.Routes)
        {
            if (r.ServerName == server.Name && r.Endpoint.Value == endpointKey)
            {
                return r;
            }
        }
        foreach (var r in config.Routes)
        {
            if (r.ServerName == server.Name)
            {
                return r;
            }
        }
        return null;
    }

    private async Task HandleConnectionAsync(
        TcpClient client,
        Route? route,
        Domain.Devices.Device? device,
        CancellationToken ct
    )
    {
        using var scope = _logger.BeginScope(
            new
            {
                Protocol = "socket",
                RemoteEndpoint = client.Client.RemoteEndPoint?.ToString() ?? "unknown",
                RouteEndpoint = route?.Endpoint.Value ?? "(none)",
            }
        );

        try
        {
            using var tcp = client;
            using var stream = tcp.GetStream();
            using var streamReader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
            var reader = new BoundedLineReader(streamReader, MaxLineChars);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
            {
                NewLine = "\n",
                AutoFlush = true,
            };

            _logger.LogInformation("client connected");

            if (route is null || device is null)
            {
                _logger.LogWarning("no route / device configured; closing connection");
                return;
            }

            await _refresher.RefreshOrWarnAsync(device, _logger, ct);
            if (Failed(_backendFactory.CreateFor(device), out var backend))
            {
                return;
            }

            if (Failed(await backend.OpenAsync(device, ct), out _))
            {
                return;
            }

            // Started on the first SCPI line, not at accept: TCP probes
            // (Docker HEALTHCHECK, port scanners) connect and send nothing,
            // and a span per probe would be telemetry noise.
            System.Diagnostics.Activity? sessionActivity = null;

            try
            {
                while (!ct.IsCancellationRequested)
                {
                    string? line;
                    try
                    {
                        line = await reader.ReadLineAsync(ct);
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                    catch (InvalidDataException ex)
                    {
                        _logger.LogWarning("closing connection: {Reason}", ex.Message);
                        break;
                    }
                    if (line is null)
                    {
                        break;
                    }
                    var trimmed = ScpiMessage.TrimEnd(line);
                    if (trimmed.Length == 0)
                    {
                        continue;
                    }

                    // Pick up an out-of-process scenario re-binding mid-connection:
                    // a client may hold one long-lived connection while a separate
                    // `mock scenario activate` runs. Refreshed per request so the
                    // change is observed without reconnecting. The refresher
                    // re-applies only when the bound scenario name changed (scene
                    // state is preserved otherwise).
                    await _refresher.RefreshOrWarnAsync(device, _logger, ct);

                    sessionActivity ??= GatewayTelemetry.StartSession(
                        "socket",
                        route.ServerName,
                        device.Name
                    );
                    using var message = GatewayTelemetry.StartMessage(
                        "socket",
                        "scpi",
                        route.ServerName,
                        device.Name,
                        sessionActivity,
                        remoteParent: default
                    );
                    if (ScpiMessage.IsQuery(trimmed))
                    {
                        _logger.LogDebug("query {Request}", TraceText.Clip(trimmed));
                        if (Failed(ScpiQuery.From(trimmed), out var q))
                        {
                            GatewayTelemetry.Complete(message, ok: false);
                            continue;
                        }
                        var started = System.Diagnostics.Stopwatch.GetTimestamp();
                        if (Failed(await backend.QueryAsync(device, q, ct), out var responseText))
                        {
                            GatewayTelemetry.Complete(message, ok: false);
                            break;
                        }
                        GatewayTelemetry.Complete(message, ok: true);
                        _logger.LogDebug(
                            "response {Response} after {Elapsed}",
                            TraceText.Clip(responseText),
                            System.Diagnostics.Stopwatch.GetElapsedTime(started)
                        );
                        await writer.WriteLineAsync(responseText.AsMemory(), ct);
                    }
                    else
                    {
                        _logger.LogDebug("write {Request}", TraceText.Clip(trimmed));
                        if (Failed(ScpiCommand.From(trimmed), out var c))
                        {
                            GatewayTelemetry.Complete(message, ok: false);
                            continue;
                        }
                        if (Failed(await backend.WriteAsync(device, c, ct), out _))
                        {
                            GatewayTelemetry.Complete(message, ok: false);
                            break;
                        }
                        GatewayTelemetry.Complete(message, ok: true);
                    }
                }
            }
            catch (IOException ex) when (PeerAbort.Is(ex, out var socketError))
            {
                _logger.LogInformation(
                    "client aborted the connection ({SocketError})",
                    socketError
                );
            }
            finally
            {
                sessionActivity?.Dispose();
                _ = await backend.CloseAsync(device, ct);
            }

            _logger.LogInformation("client disconnected");
        }
        catch (OperationCanceledException)
        {
            // Graceful shutdown.
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "connection terminated with unexpected error");
        }
    }

    /// <summary>
    /// Unwraps a result, logging the error side through the contract it carries
    /// (severity, message template, structured arguments, cause).
    /// </summary>
    /// <returns><c>true</c> when the result failed and the caller should stop.</returns>
    private bool Failed<T, TError>(Result<T, TError> result, out T value)
        where TError : IviError
    {
        if (result is Result<T, TError>.Ok ok)
        {
            value = ok.Value;
            return false;
        }

        if (result is Result<T, TError>.Error error)
        {
            _logger.LogIviError(error.Err);
        }

        value = default!;
        return true;
    }
}
