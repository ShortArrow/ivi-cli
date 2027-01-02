using IviCli.Application.Backends;
using IviCli.Domain;
using IviCli.Domain.Devices;
using IviCli.Domain.Scpi;
using IviCli.Domain.Visa;
using IviCli.Infrastructure.Backends;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Infrastructure.Tests.Backends;

/// <summary>
/// Dispatch tests for <see cref="DefaultBackendFactory"/>'s resource-string
/// resolver. The fakes count which backend was selected so we can assert
/// the LanDevice discriminator wires up the right transport.
/// </summary>
public sealed class DefaultBackendFactoryTests
{
    [Fact]
    public void Inst0_resource_selects_vxi11_backend()
    {
        var fallback = new MarkerBackend("fallback");
        var local = new MarkerBackend("local");
        var hislip = new MarkerBackend("hislip");
        var vxi11 = new MarkerBackend("vxi11");
        var factory = new DefaultBackendFactory(
            fallback,
            localBackend: local,
            hislipBackend: hislip,
            vxi11Backend: vxi11
        );

        var device = BuildDevice("TCPIP0::127.0.0.1::inst0::INSTR");
        var picked = ((MarkerBackend)factory.CreateFor(device).ShouldBeOk()).Tag;

        picked.ShouldBe("vxi11");
    }

    [Fact]
    public void Active_scenario_short_circuits_vxi11_and_socket_but_not_hislip()
    {
        // Issue #25 + v0.2.1 refinement. When the fallback backend
        // reports an active scenario, dispatches that would otherwise
        // try a real transport with nothing listening
        // (VXI-11 / SOCKET / Local / placeholder INSTR) collapse to
        // the fallback so the gateway answers from scenes. HiSlip
        // resources are deliberately EXCLUDED because they are the
        // user's explicit "reach this network endpoint" signal —
        // typically the ivi-cli gateway itself. Re-routing HiSlip to
        // FakeBackend on the client side would prevent every
        // ivicli invocation from crossing the wire and would reset
        // FSM transitions every call.
        var fallback = new ScenarioAwareMarkerBackend("fallback", hasActiveScenario: true);
        var vxi11 = new MarkerBackend("vxi11");
        var hislip = new MarkerBackend("hislip");
        var socket = new MarkerBackend("socket");
        var factory = new DefaultBackendFactory(
            fallback,
            hislipBackend: hislip,
            vxi11Backend: vxi11,
            socketBackend: socket
        );

        var vxi11Device = BuildDevice("TCPIP0::127.0.0.1::inst0::INSTR");
        var hislipDevice = BuildDevice("TCPIP0::127.0.0.1::hislip0::INSTR");
        var socketDevice = BuildDevice("TCPIP0::127.0.0.1::5025::SOCKET");

        // VXI-11 + SOCKET re-route to fallback (gateway mock case).
        ((ScenarioAwareMarkerBackend)factory.CreateFor(vxi11Device).ShouldBeOk()).Tag.ShouldBe(
            "fallback"
        );
        ((ScenarioAwareMarkerBackend)factory.CreateFor(socketDevice).ShouldBeOk()).Tag.ShouldBe(
            "fallback"
        );

        // HiSlip stays on HiSlipBackend so client ivicli still hits
        // the gateway across the wire — even with scenario active.
        ((MarkerBackend)factory.CreateFor(hislipDevice).ShouldBeOk()).Tag.ShouldBe("hislip");
    }

    [Fact]
    public void Inactive_scenario_on_fallback_does_not_outrank_resource_shape_dispatch()
    {
        // The flip side of the scenario-aware shortcut: when the
        // fallback reports no active scenario, dispatch follows the
        // VisaResource shape exactly as before, so real transport
        // backends still receive their normal traffic.
        var fallback = new ScenarioAwareMarkerBackend("fallback", hasActiveScenario: false);
        var vxi11 = new MarkerBackend("vxi11");
        var factory = new DefaultBackendFactory(fallback, vxi11Backend: vxi11);

        var device = BuildDevice("TCPIP0::127.0.0.1::inst0::INSTR");
        var picked = ((MarkerBackend)factory.CreateFor(device).ShouldBeOk()).Tag;

        picked.ShouldBe("vxi11");
    }

    [Fact]
    public void Hislip0_resource_still_selects_hislip_even_when_inst_prefix_resolver_present()
    {
        var fallback = new MarkerBackend("fallback");
        var hislip = new MarkerBackend("hislip");
        var vxi11 = new MarkerBackend("vxi11");
        var factory = new DefaultBackendFactory(
            fallback,
            hislipBackend: hislip,
            vxi11Backend: vxi11
        );

        var device = BuildDevice("TCPIP0::127.0.0.1::hislip0::INSTR");
        var picked = ((MarkerBackend)factory.CreateFor(device).ShouldBeOk()).Tag;

        picked.ShouldBe("hislip");
    }

    /// <summary>
    /// A port name opens on the Serial backend, and a board number on the
    /// backend that looks the board up (ADR 0055 §2).
    /// </summary>
    [Theory]
    [InlineData("ASRL/dev/ttyUSB0::INSTR", "serial")]
    [InlineData("ASRLCOM3::INSTR", "serial")]
    [InlineData("ASRL1::INSTR", "board")]
    public void A_serial_resource_selects_its_backend(string resource, string expected)
    {
        var factory = new DefaultBackendFactory(
            new MarkerBackend("fallback"),
            localBackend: new MarkerBackend("local"),
            serialBackend: new MarkerBackend("serial"),
            asrlBoardBackend: new MarkerBackend("board")
        );

        var picked = (MarkerBackend)factory.CreateFor(BuildDevice(resource)).ShouldBeOk();

        picked.Tag.ShouldBe(expected);
    }

    /// <summary>
    /// <c>IVICLI_MOCK_ONLY</c> registers no transport backend, so a serial
    /// device answers from the mock like every other kind (ADR 0055 §2).
    /// </summary>
    [Theory]
    [InlineData("ASRL1::INSTR")]
    [InlineData("ASRL/dev/ttyUSB0::INSTR")]
    public void A_serial_resource_with_no_serial_backend_reaches_the_mock(string resource)
    {
        var factory = new DefaultBackendFactory(new MarkerBackend("fallback"));

        var picked = (MarkerBackend)factory.CreateFor(BuildDevice(resource)).ShouldBeOk();

        picked.Tag.ShouldBe("fallback");
    }

    [Theory]
    [InlineData("ASRL1::INSTR")]
    [InlineData("ASRL/dev/ttyUSB0::INSTR")]
    public void A_serial_resource_with_an_active_scenario_reaches_the_mock(string resource)
    {
        var factory = new DefaultBackendFactory(
            new ScenarioAwareMarkerBackend("fallback", hasActiveScenario: true),
            serialBackend: new MarkerBackend("serial"),
            asrlBoardBackend: new MarkerBackend("board")
        );

        var picked = (ScenarioAwareMarkerBackend)
            factory.CreateFor(BuildDevice(resource)).ShouldBeOk();

        picked.Tag.ShouldBe("fallback");
    }

    [Fact]
    public void A_mock_resource_with_a_bound_scenario_reaches_the_mock()
    {
        var factory = new DefaultBackendFactory(
            new ScenarioAwareMarkerBackend("fallback", hasActiveScenario: true),
            localBackend: new MarkerBackend("local"),
            vxi11Backend: new MarkerBackend("vxi11")
        );

        var picked = (ScenarioAwareMarkerBackend)
            factory.CreateFor(BuildDevice("MOCK::INSTR")).ShouldBeOk();

        picked.Tag.ShouldBe("fallback");
    }

    /// <summary>
    /// An unbound <c>MOCK::INSTR</c> device has nothing to dial, so it fails
    /// with its own error, even where the fallback is the Fake backend that
    /// a transport with no registration reaches (ADR 0056 §2).
    /// </summary>
    [Fact]
    public void A_mock_resource_with_no_bound_scenario_fails_as_unbound()
    {
        var factory = new DefaultBackendFactory(
            new ScenarioAwareMarkerBackend("fallback", hasActiveScenario: false)
        );

        factory
            .CreateFor(BuildDevice("MOCK::INSTR"))
            .ShouldBeError()
            .ShouldBeOfType<NoScenarioBound>()
            .DeviceName.Value.ShouldBe("d");
    }

    [Fact]
    public void A_mock_resource_fails_as_unbound_when_the_fallback_holds_no_scenarios()
    {
        var factory = new DefaultBackendFactory(new MarkerBackend("fallback"));

        factory
            .CreateFor(BuildDevice("MOCK::INSTR"))
            .ShouldBeError()
            .ShouldBeOfType<NoScenarioBound>();
    }

    [Theory]
    [InlineData("TCPIP0::host::inst0::INSTR")]
    [InlineData("TCPIP0::host::5025::SOCKET")]
    [InlineData("USB0::0x1234::0x5678::SN::INSTR")]
    [InlineData("GPIB0::5::INSTR")]
    [InlineData("ASRL1::INSTR")]
    [InlineData("ASRL/dev/ttyUSB0::INSTR")]
    [InlineData("MOCK::INSTR")]
    public void A_device_whose_simulation_cannot_be_read_is_not_routed_to_its_instrument(
        string resource
    )
    {
        RefusingFactory()
            .CreateFor(BuildDevice(resource))
            .ShouldBeError()
            .ShouldBeOfType<SimulationUnreadable>()
            .DeviceName.Value.ShouldBe("d");
    }

    /// <summary>
    /// A scenario never answers for a HiSLIP device on the client side, so a
    /// scenario that cannot be read says nothing about it.
    /// </summary>
    [Fact]
    public void A_HiSLIP_device_is_routed_although_its_simulation_cannot_be_read()
    {
        RefusingFactory().CreateFor(BuildDevice("TCPIP0::host::hislip0::INSTR")).ShouldBeOk();
    }

    /// <summary>Under <c>IVICLI_MOCK_ONLY</c> nothing connects out.</summary>
    [Fact]
    public void A_refused_device_still_reaches_the_fallback_when_it_has_no_transport()
    {
        var fallback = new MarkerBackend("fallback");
        new DefaultBackendFactory(fallback, refusals: Refusing())
            .CreateFor(BuildDevice("TCPIP0::host::5025::SOCKET"))
            .ShouldBeOk()
            .ShouldBeSameAs(fallback);
    }

    private static DefaultBackendFactory RefusingFactory() =>
        new(
            new MarkerBackend("fallback"),
            localBackend: new MarkerBackend("local"),
            hislipBackend: new MarkerBackend("hislip"),
            socketBackend: new MarkerBackend("socket"),
            vxi11Backend: new MarkerBackend("vxi11"),
            serialBackend: new MarkerBackend("serial"),
            asrlBoardBackend: new MarkerBackend("board"),
            refusals: Refusing()
        );

    private static SimulationRefusals Refusing()
    {
        var refusals = new SimulationRefusals();
        refusals.Refuse(
            DeviceName.From("d").ShouldBeOk(),
            new SimulationDoubt("unreadable", "repair it")
        );
        return refusals;
    }

    private static Device BuildDevice(string resource) =>
        new(
            DeviceName.From("d").ShouldBeOk(),
            VisaResource.Parse(resource).ShouldBeOk(),
            Timeout.FromMilliseconds(1000).ShouldBeOk()
        );

    private sealed class MarkerBackend : IIviBackend
    {
        public MarkerBackend(string tag)
        {
            Tag = tag;
        }

        public string Tag { get; }

        public Task<Result<Unit, BackendError>> OpenAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<Unit, BackendError>> CloseAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<Unit, BackendError>> WriteAsync(
            Device device,
            ScpiCommand command,
            CancellationToken ct
        ) => Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<string, BackendError>> QueryAsync(
            Device device,
            ScpiQuery query,
            CancellationToken ct
        ) => Task.FromResult(Result.Success<string, BackendError>(Tag));

        public Task<Result<string, BackendError>> ReadAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<string, BackendError>(Tag));

        public Task<Result<Unit, BackendError>> TriggerAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

#pragma warning disable CS1998
        public async IAsyncEnumerable<ServiceRequest> ServiceRequestStream(
            Device device,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct
        )
        {
            yield break;
        }
#pragma warning restore CS1998
    }

    private sealed class ScenarioAwareMarkerBackend : IScenarioAwareBackend
    {
        public ScenarioAwareMarkerBackend(string tag, bool hasActiveScenario)
        {
            Tag = tag;
            HasActiveScenario = hasActiveScenario;
        }

        public string Tag { get; }
        public bool HasActiveScenario { get; }

        public bool HasActiveScenarioFor(Device device) => HasActiveScenario;

        public Task<Result<Unit, BackendError>> OpenAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<Unit, BackendError>> CloseAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<Unit, BackendError>> WriteAsync(
            Device device,
            ScpiCommand command,
            CancellationToken ct
        ) => Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

        public Task<Result<string, BackendError>> QueryAsync(
            Device device,
            ScpiQuery query,
            CancellationToken ct
        ) => Task.FromResult(Result.Success<string, BackendError>(Tag));

        public Task<Result<string, BackendError>> ReadAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<string, BackendError>(Tag));

        public Task<Result<Unit, BackendError>> TriggerAsync(Device device, CancellationToken ct) =>
            Task.FromResult(Result.Success<Unit, BackendError>(Unit.Value));

#pragma warning disable CS1998
        public async IAsyncEnumerable<ServiceRequest> ServiceRequestStream(
            Device device,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct
        )
        {
            yield break;
        }
#pragma warning restore CS1998
    }
}
