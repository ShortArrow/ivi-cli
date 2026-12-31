using System.CommandLine;
using IviCli.Application.Backends;
using IviCli.Application.Configuration;
using IviCli.Application.Devices;
using IviCli.Application.Session;
using IviCli.Cli.Commands;
using IviCli.Domain;
using IviCli.Domain.Configuration;
using IviCli.Domain.Devices;
using IviCli.Domain.Scpi;
using IviCli.Domain.Visa;
using IviCli.TestKit;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>
/// <c>visa query</c>, <c>visa read</c> and <c>visa write</c> print the reason
/// a backend gave for a lost connection, so a reply over the size limit reads
/// differently from a dead cable.
/// </summary>
[Collection(ConsoleRedirection.Name)]
public sealed class VisaTransportFailureOutputTests
{
    private const string Reason =
        "VXI-11 device_read failed: VXI-11 reply of 16777217 bytes exceeds the 16777216-byte limit";

    [Theory]
    [InlineData("query", new[] { "dut", "*IDN?" })]
    [InlineData("read", new[] { "dut" })]
    [InlineData("write", new[] { "dut", "*RST" })]
    public async Task A_lost_connection_prints_the_backend_reason(string operation, string[] args)
    {
        var services = Services();
        var command = operation switch
        {
            "query" => VisaQueryCommand.Build(services),
            "read" => VisaReadCommand.Build(services),
            _ => VisaWriteCommand.Build(services),
        };

        var (exitCode, error) = await Run(command, args);

        exitCode.ShouldBe(3);
        error.Trim().ShouldBe($"error: transport failure during {operation}: {Reason}.");
    }

    private static ServiceProvider Services()
    {
        var device = new Device(
            DeviceName.From("dut").ShouldBeOk(),
            VisaResource.Parse("TCPIP0::1.2.3.4::inst0::INSTR").ShouldBeOk(),
            IviCli.Domain.Timeout.FromMilliseconds(3000).ShouldBeOk()
        );
        var store = new FakeConfigStore(ConfigDocument.Empty.AddDevice(device).ShouldBeOk());
        return new ServiceCollection()
            .AddSingleton<IConfigStore>(store)
            .AddSingleton<ISessionStore>(new FakeSessionStore())
            .AddSingleton<IBackendFactory>(new FakeBackendFactory(new DisconnectingBackend()))
            .AddSingleton<QueryDeviceCommandHandler>()
            .AddSingleton<ReadDeviceCommandHandler>()
            .AddSingleton<WriteDeviceCommandHandler>()
            .AddLogging()
            .BuildServiceProvider();
    }

    private static async Task<(int ExitCode, string Error)> Run(Command command, string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var originalOut = Console.Out;
        var originalError = Console.Error;
        Console.SetOut(output);
        Console.SetError(error);
        try
        {
            var exitCode = await command
                .Parse(args)
                .InvokeAsync(cancellationToken: TestContext.Current.CancellationToken);
            return (exitCode, error.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>A backend whose every I/O call loses the connection.</summary>
    private sealed class DisconnectingBackend : IIviBackend
    {
        private static Task<Result<T, BackendError>> Lost<T>() =>
            Task.FromResult(Result.Failure<T, BackendError>(new TransportDisconnected(Reason)));

        public Task<Result<Unit, BackendError>> OpenAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<Unit, BackendError>> CloseAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<Unit, BackendError>> WriteAsync(
            Device device,
            ScpiCommand command,
            CancellationToken ct
        ) => Lost<Unit>();

        public Task<Result<string, BackendError>> QueryAsync(
            Device device,
            ScpiQuery query,
            CancellationToken ct
        ) => Lost<string>();

        public Task<Result<string, BackendError>> ReadAsync(Device device, CancellationToken ct) =>
            Lost<string>();

        public Task<Result<Unit, BackendError>> TriggerAsync(Device device, CancellationToken ct) =>
            Lost<Unit>();

        public async IAsyncEnumerable<ServiceRequest> ServiceRequestStream(
            Device device,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct
        )
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
