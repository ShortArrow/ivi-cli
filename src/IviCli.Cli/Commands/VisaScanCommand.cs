using System.Collections.Immutable;
using System.CommandLine;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using IviCli.Application.Backends;
using IviCli.Application.Devices;
using IviCli.Application.Logging;
using IviCli.Domain;
using IviCli.Domain.Devices;
using IviCli.Domain.Text;
using IviCli.Domain.Visa;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IviCli.Cli.Commands;

/// <summary>Wires the <c>visa scan</c> subcommand.</summary>
public static class VisaScanCommand
{
    /// <summary>Builds the configured <see cref="Command"/>.</summary>
    public static Command Build(IServiceProvider services)
    {
        var jsonOpt = new Option<bool>("--json") { Description = "Emit machine-readable JSON." };
        var addOpt = new Option<bool>("--add")
        {
            Description =
                "Auto-register every discovered resource via `visa add` "
                + "(alias = host portion of the VISA resource). Existing names are skipped.",
        };
        var addTimeoutOpt = new Option<int>("--add-timeout-ms")
        {
            Description =
                "Per-device default operation timeout for auto-registered entries (default 3000).",
            DefaultValueFactory = _ => 3000,
        };
        var portOpt = new Option<int[]>("--port")
        {
            Description =
                "TCP-sweep the local subnet for raw-SOCKET instruments on this port "
                + "(repeatable, e.g. --port 5025 --port 1394). Also probed on every "
                + "discovered host. Without this flag only broadcast/mDNS discovery runs.",
            AllowMultipleArgumentsPerToken = true,
            DefaultValueFactory = _ => Array.Empty<int>(),
        };
        var subnetOpt = new Option<string?>("--subnet")
        {
            Description =
                "Sweep this CIDR (e.g. 192.168.3.0/24) instead of the auto-detected local subnets.",
        };
        var hostOpt = new Option<string?>("--host")
        {
            Description = "Probe only this single host (no subnet sweep).",
        };
        var verboseOpt = new Option<bool>("--verbose")
        {
            Description =
                "Send *IDN? to each discovered SOCKET endpoint to report the model, "
                + "and show diagnostics such as the resolved VXI-11 Core port.",
        };

        var command = new Command(
            "scan",
            "Enumerate VISA resources visible to the registered backends "
                + "(LXI mDNS + VXI-11 portmapper broadcast, plus optional --port TCP sweep, ADR 0008)."
        );
        command.Options.Add(jsonOpt);
        command.Options.Add(addOpt);
        command.Options.Add(addTimeoutOpt);
        command.Options.Add(portOpt);
        command.Options.Add(subnetOpt);
        command.Options.Add(hostOpt);
        command.Options.Add(verboseOpt);

        command.SetAction(
            async (parseResult, ct) =>
            {
                var json = parseResult.GetValue(jsonOpt);
                var add = parseResult.GetValue(addOpt);
                var addTimeoutMs = parseResult.GetValue(addTimeoutOpt);
                var options = new ScanOptions(
                    (parseResult.GetValue(portOpt) ?? []).ToImmutableArray(),
                    parseResult.GetValue(subnetOpt),
                    parseResult.GetValue(hostOpt),
                    parseResult.GetValue(verboseOpt)
                );

                var handler = services.GetRequiredService<ScanDevicesQueryHandler>();
                var logger = services.GetRequiredService<ILogger<ScanDevicesQueryHandler>>();

                var result = await handler.HandleAsync(new ScanDevicesQuery(options), ct);
                return result switch
                {
                    Result<ScanResult, ScanDevicesError>.Ok ok => await SuccessAsync(
                        ok.Value,
                        json,
                        add,
                        addTimeoutMs,
                        services,
                        ct
                    ),
                    Result<ScanResult, ScanDevicesError>.Error err => Fail(err.Err, logger),
                    _ => ExitCodeMapper.GenericFailure,
                };
            }
        );

        return command;
    }

    private static async Task<int> SuccessAsync(
        ScanResult scan,
        bool emitJson,
        bool autoAdd,
        int addTimeoutMs,
        IServiceProvider services,
        CancellationToken ct
    )
    {
        var exit = Success(scan, emitJson);
        if (!autoAdd || scan.Resources.IsEmpty)
        {
            return exit;
        }

        var addHandler = services.GetRequiredService<AddDeviceCommandHandler>();
        var added = 0;
        var skipped = 0;
        foreach (var r in scan.Resources)
        {
            var alias = DeriveAlias(r.Resource);
            var addResult = await addHandler.HandleAsync(
                new AddDeviceCommand(alias, FormatResource(r.Resource), addTimeoutMs),
                ct
            );
            switch (addResult)
            {
                case Result<Domain.Devices.Device, AddDeviceError>.Ok ok:
                    Console.WriteLine(
                        $"  added: {ok.Value.Name.Value} → {FormatResource(r.Resource)}"
                    );
                    added++;
                    break;
                case Result<Domain.Devices.Device, AddDeviceError>.Error err
                    when err.Err is AddDeviceNameTaken:
                    Console.WriteLine($"  skipped (alias taken): {alias}");
                    skipped++;
                    break;
                case Result<Domain.Devices.Device, AddDeviceError>.Error err:
                    Console.Error.WriteLine(
                        $"  failed to add {alias}: {IviErrorMessages.Render(err.Err)}"
                    );
                    break;
            }
        }
        Console.WriteLine($"auto-add: {added} added, {skipped} skipped.");
        return exit;
    }

    /// <summary>
    /// Derives a CLI alias from a discovered resource. Preference order:
    /// <list type="number">
    /// <item>TCPIP host portion lowercased, underscored.</item>
    /// <item>USB serial number.</item>
    /// <item>GPIB primary address.</item>
    /// <item>The last part of a serial port's name, or the ASRL board number.</item>
    /// </list>
    /// The alias is intentionally deterministic so re-running <c>scan --add</c>
    /// produces the same name and the second attempt cleanly skips.
    /// </summary>
    public static string DeriveAlias(VisaResource resource) =>
        FitDeviceName(
            resource switch
            {
                VisaResource.Tcpip t => HostAlias(t.Host),
                VisaResource.TcpipSocket s => $"{HostAlias(s.Host)}_{s.Port}",
                VisaResource.Usb u => $"usb_{Sanitize(u.SerialNumber)}",
                VisaResource.Gpib g => $"gpib_{g.PrimaryAddress}",
                VisaResource.AsrlPort p => PortAlias(p.Port),
                VisaResource.AsrlBoard b => $"asrl{b.Board}",
                _ => "device",
            }
        );

    // A DeviceName is at most DeviceName.MaxLength characters.
    private static string FitDeviceName(string alias) =>
        alias.Length <= DeviceName.MaxLength ? alias : alias[..DeviceName.MaxLength].TrimEnd('_');

    // The last part of a port's path, which starts with a letter for the
    // usual names (ttyUSB0, COM3); anything else is prefixed like a numeric host.
    private static string PortAlias(string port)
    {
        var sanitized = Sanitize(port[(port.LastIndexOfAny(['/', '\\']) + 1)..]);
        return sanitized.Length > 0 && char.IsAsciiLetterLower(sanitized[0])
            ? sanitized
            : $"asrl_{sanitized}".TrimEnd('_');
    }

    // A DeviceName must start with a lowercase letter, which a numeric
    // host (an IP address) cannot supply on its own.
    private static string HostAlias(string host)
    {
        var sanitized = Sanitize(host);
        return sanitized.Length > 0 && char.IsAsciiLetterLower(sanitized[0])
            ? sanitized
            : $"host_{sanitized}".TrimEnd('_');
    }

    /// <summary>
    /// Renders an unmasked VISA resource string suitable for
    /// <see cref="AddDeviceCommand"/>. Delegates to
    /// <see cref="VisaResource.ToCanonical"/> so the value the CLI emits
    /// round-trips through the parser unchanged.
    /// </summary>
    public static string FormatResource(VisaResource resource) => resource.ToCanonical();

    // The output must satisfy the DeviceName grammar ([a-z][a-z0-9_]*),
    // so anything outside it — including '-' — maps to '_'.
    private static string Sanitize(string raw)
    {
        var lower = raw.ToLowerInvariant();
        var safe = new string(
            lower
                .Select(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) ? c : '_')
                .ToArray()
        );
        return safe.Trim('_');
    }

    private static int Success(ScanResult scan, bool emitJson)
    {
        if (emitJson)
        {
            Console.Write(RenderJson(scan));
        }
        else
        {
            foreach (var line in RenderHuman(scan))
            {
                Console.WriteLine(line);
            }
        }
        return ExitCodeMapper.Success;
    }

    /// <summary>
    /// Renders the scan as the JSON emitted with <c>--json</c>:
    /// <c>{"discovered":[{"index":1,"resource":"…","idn":null,"detail":null}]}</c>,
    /// numbered in discovery order. Text other than ASCII is written as is.
    /// </summary>
    public static string RenderJson(ScanResult scan)
    {
        using var stream = new MemoryStream();
        using (
            var json = new Utf8JsonWriter(
                stream,
                new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }
            )
        )
        {
            json.WriteStartObject();
            json.WriteStartArray("discovered");
            for (var i = 0; i < scan.Resources.Length; i++)
            {
                var r = scan.Resources[i];
                json.WriteStartObject();
                json.WriteNumber("index", i + 1);
                json.WriteString("resource", FormatResource(r.Resource));
                json.WriteString("idn", r.Idn);
                json.WriteString("detail", r.Detail);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }

    /// <summary>
    /// Renders the human-readable scan listing: one numbered group per
    /// endpoint, its access paths indented beneath it. A group whose single
    /// member already spells out the group key — a USB or GPIB resource,
    /// which groups by its own resource string — collapses to that one line
    /// instead of repeating itself as its own child.
    /// </summary>
    public static IReadOnlyList<string> RenderHuman(ScanResult scan)
    {
        var inv = CultureInfo.InvariantCulture;
        if (scan.Resources.IsEmpty)
        {
            return ["(no resources discovered)"];
        }

        var lines = new List<string>();
        var groups = scan
            .Resources.GroupBy(GroupKey, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => SortKey(g.First()), StringComparer.OrdinalIgnoreCase)
            .ToList();
        for (var i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            var members = group
                .OrderBy(r => FormatResource(r.Resource), StringComparer.Ordinal)
                .ToList();
            var header = string.Create(inv, $"[{i + 1}] {group.Key}");
            if (members is [var only] && FormatResource(only.Resource) == group.Key)
            {
                lines.Add($"{header}{Suffixes(only)}");
                continue;
            }
            lines.Add(header);
            lines.AddRange(members.Select(r => $"      {FormatResource(r.Resource)}{Suffixes(r)}"));
        }
        return lines;
    }

    private static string Suffixes(DiscoveredResource r)
    {
        var suffix = r.Idn is not null ? $"   [{DisplayText.Clip(r.Idn)}]" : string.Empty;
        return r.Detail is not null ? $"{suffix}   ({DisplayText.Clip(r.Detail)})" : suffix;
    }

    /// <summary>
    /// Groups discovered resources by the endpoint they share: the host for
    /// TCPIP-family resources (so a device's VXI-11 / HiSLIP / SCPI-RAW access
    /// paths list together), otherwise the resource string itself.
    /// </summary>
    /// <summary>
    /// Orders the groups: by group key, except that a serial port sorts by
    /// its port name, so <c>COM10</c> comes before <c>COM100</c> as the
    /// scanner numbered them.
    /// </summary>
    private static string SortKey(DiscoveredResource r) =>
        r.Resource is VisaResource.AsrlPort p ? $"ASRL{p.Port}" : GroupKey(r);

    private static string GroupKey(DiscoveredResource r) =>
        r.Resource switch
        {
            VisaResource.Tcpip t => t.Host,
            VisaResource.TcpipSocket s => s.Host,
            _ => FormatResource(r.Resource),
        };

    private static int Fail(ScanDevicesError error, ILogger logger)
    {
        logger.LogIviError(error);
        Console.Error.WriteLine("error: scan failed.");
        return ExitCodeMapper.TransportError;
    }
}
