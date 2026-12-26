using IviCli.Application.Scripting;
using IviCli.Backends.Fake;
using IviCli.Domain;
using IviCli.Domain.Configuration;
using IviCli.Domain.Devices;
using IviCli.Domain.Visa;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Application.Tests.Scripting;

public sealed class MonitorDeviceCommandHandlerTests
{
    private static readonly Device Dut = new(
        DeviceName.From("dut").ShouldBeOk(),
        VisaResource.Parse("TCPIP0::127.0.0.1::inst0::INSTR").ShouldBeOk(),
        Timeout.FromMilliseconds(1000).ShouldBeOk()
    );

    private static MonitorDeviceCommandHandler Handler()
    {
        var doc = ConfigDocument.Empty.AddDevice(Dut).ShouldBeOk();
        var fake = new FakeBackend().RespondToQuery(Dut.Name, "*IDN?", "FAKE,FAKE,0,1.0");
        return new MonitorDeviceCommandHandler(
            new FakeConfigStore(doc),
            new FakeSessionStore(),
            new FakeBackendFactory(fake)
        );
    }

    [Fact]
    public async Task HandleAsync_rejects_a_zero_interval()
    {
        var samples = new List<MonitorSample>();

        var result = await Handler()
            .HandleAsync(
                new MonitorDeviceCommand("dut", "*IDN?", TimeSpan.Zero, Count: 1),
                s =>
                {
                    samples.Add(s);
                    return Task.CompletedTask;
                },
                TestContext.Current.CancellationToken
            );

        result.ShouldBeError().ShouldBeOfType<MonitorDeviceInvalidInterval>();
        samples.ShouldBeEmpty();
    }

    [Fact]
    public async Task HandleAsync_emits_exactly_Count_samples()
    {
        var samples = new List<MonitorSample>();

        var result = await Handler()
            .HandleAsync(
                new MonitorDeviceCommand("dut", "*IDN?", TimeSpan.FromMilliseconds(1), Count: 2),
                s =>
                {
                    samples.Add(s);
                    return Task.CompletedTask;
                },
                TestContext.Current.CancellationToken
            );

        result.ShouldBeOk();
        samples.Count.ShouldBe(2);
    }
}
