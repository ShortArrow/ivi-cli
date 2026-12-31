using IviCli.Application.Backends;
using IviCli.Application.Devices;
using IviCli.Cli.Commands;
using IviCli.Domain.Visa;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>
/// Locks in the pure helpers <see cref="VisaScanCommand.DeriveAlias"/>
/// and <see cref="VisaScanCommand.FormatResource"/> used by the
/// <c>visa scan --add</c> flow (Batch W).
/// </summary>
public sealed class VisaScanCommandTests
{
    [Theory]
    [InlineData("TCPIP0::192.168.1.10::hislip0::INSTR", "host_192_168_1_10")]
    [InlineData("TCPIP0::psu-lab.local::inst0::INSTR", "psu_lab_local")]
    public void DeriveAlias_TCPIP_uses_sanitised_host(string raw, string expected)
    {
        var resource = VisaResource.Parse(raw).ShouldBeOk();
        VisaScanCommand.DeriveAlias(resource).ShouldBe(expected);
    }

    [Fact]
    public void DeriveAlias_USB_includes_serial()
    {
        var resource = VisaResource.Parse("USB0::0x1234::0x5678::ABC987::INSTR").ShouldBeOk();
        VisaScanCommand.DeriveAlias(resource).ShouldBe("usb_abc987");
    }

    [Fact]
    public void DeriveAlias_GPIB_includes_primary_address()
    {
        var resource = VisaResource.Parse("GPIB0::17::INSTR").ShouldBeOk();
        VisaScanCommand.DeriveAlias(resource).ShouldBe("gpib_17");
    }

    [Theory]
    [InlineData("ASRL/dev/ttyUSB0::INSTR", "ttyusb0")]
    [InlineData("ASRLCOM3::INSTR", "com3")]
    [InlineData("ASRL/dev/serial/by-id/usb-FTDI_A1-if00::INSTR", "usb_ftdi_a1_if00")]
    [InlineData("ASRL/dev/0x1::INSTR", "asrl_0x1")]
    [InlineData("ASRL1::INSTR", "asrl1")]
    public void DeriveAlias_ASRL_uses_the_last_part_of_the_port(string raw, string expected)
    {
        var resource = VisaResource.Parse(raw).ShouldBeOk();
        VisaScanCommand.DeriveAlias(resource).ShouldBe(expected);
    }

    [Fact]
    public void DeriveAlias_fits_a_long_port_name_into_a_device_name()
    {
        var resource = VisaResource.Parse($"ASRL/dev/{new string('a', 70)}::INSTR").ShouldBeOk();

        var alias = VisaScanCommand.DeriveAlias(resource);

        Domain.Devices.DeviceName.From(alias).ShouldBeOk();
        alias.ShouldBe(new string('a', 64));
    }

    [Fact]
    public void RenderHuman_lists_serial_ports_in_port_name_order()
    {
        var scan = ScanOf(
            Discovered("ASRLCOM13::INSTR"),
            Discovered("ASRLCOM100::INSTR"),
            Discovered("ASRLCOM10::INSTR")
        );

        VisaScanCommand
            .RenderHuman(scan)
            .ShouldBe(["[1] ASRLCOM10::INSTR", "[2] ASRLCOM100::INSTR", "[3] ASRLCOM13::INSTR"]);
    }

    [Fact]
    public void RenderHuman_shows_a_serial_port_with_its_registration_line()
    {
        var scan = ScanOf(
            Discovered("ASRLCOM3::INSTR", detail: "register with: ivicli visa asrl add 1 COM3")
        );

        VisaScanCommand
            .RenderHuman(scan)
            .ShouldBe(["[1] ASRLCOM3::INSTR   (register with: ivicli visa asrl add 1 COM3)"]);
    }

    [Fact]
    public void RenderJson_escapes_the_resource_the_idn_and_the_detail()
    {
        var scan = ScanOf(
            Discovered(@"ASRL\\.\COM10::INSTR", "ACME \"X\",1", "line\tbreak"),
            Discovered("GPIB0::17::INSTR")
        );

        VisaScanCommand
            .RenderJson(scan)
            .ShouldBe(
                """
                {"discovered":[{"index":1,"resource":"ASRL\\\\.\\COM10::INSTR","idn":"ACME \"X\",1","detail":"line\tbreak"},{"index":2,"resource":"GPIB0::17::INSTR","idn":null,"detail":null}]}

                """
            );
    }

    [Theory]
    [InlineData("TCPIP0::192.168.1.10::hislip0::INSTR")]
    [InlineData("TCPIP0::psu-lab.local::inst0::INSTR")]
    [InlineData("TCPIP0::10.0.0.5::5025::SOCKET")]
    [InlineData("USB0::0x0b3e::0x1049::DN001677::INSTR")]
    [InlineData("USB0::0x1234::0x5678::ABC-987::0::INSTR")]
    [InlineData("GPIB0::17::INSTR")]
    [InlineData("ASRL/dev/ttyUSB0::INSTR")]
    [InlineData("ASRLCOM3::INSTR")]
    [InlineData("ASRL1::INSTR")]
    [InlineData("ASRL/dev/serial/by-id/usb-FTDI_A1-if00::INSTR")]
    [InlineData("ASRL/dev/0x1::INSTR")]
    public void DeriveAlias_always_yields_a_registrable_device_name(string raw)
    {
        // Given a discovered resource of any supported shape
        var resource = VisaResource.Parse(raw).ShouldBeOk();

        // When an alias is derived for auto-registration
        var alias = VisaScanCommand.DeriveAlias(resource);

        // Then the alias must satisfy the DeviceName grammar, or
        // `visa scan --add` cannot register what it just discovered
        Domain.Devices.DeviceName.From(alias).ShouldBeOk();
    }

    [Fact]
    public void RenderHuman_collapses_a_group_that_repeats_its_own_key()
    {
        // Given a lone USB resource, whose group key is the resource string itself
        var scan = ScanOf(Discovered("USB0::0x0b3e::0x1049::DN001677::INSTR"));

        // When the human listing is rendered
        var lines = VisaScanCommand.RenderHuman(scan);

        // Then the header carries the resource and no child repeats it
        lines.ShouldBe(["[1] USB0::0x0b3e::0x1049::DN001677::INSTR"]);
    }

    [Fact]
    public void RenderHuman_keeps_idn_and_detail_on_a_collapsed_group()
    {
        var scan = ScanOf(
            Discovered("USB0::0x0b3e::0x1049::DN001677::INSTR", "ACME,PSU,1,2.0", "USBTMC")
        );

        var lines = VisaScanCommand.RenderHuman(scan);

        lines.ShouldBe(["[1] USB0::0x0b3e::0x1049::DN001677::INSTR   [ACME,PSU,1,2.0]   (USBTMC)"]);
    }

    [Fact]
    public void RenderHuman_keeps_the_header_and_children_for_a_multi_path_host()
    {
        // Given one host reachable over two access paths
        var scan = ScanOf(
            Discovered("TCPIP0::192.168.3.10::inst0::INSTR"),
            Discovered("TCPIP0::192.168.3.10::5025::SOCKET")
        );

        // When the human listing is rendered
        var lines = VisaScanCommand.RenderHuman(scan);

        // Then the host heads the group and both paths stay indented under it
        lines.ShouldBe([
            "[1] 192.168.3.10",
            "      TCPIP0::192.168.3.10::5025::SOCKET",
            "      TCPIP0::192.168.3.10::inst0::INSTR",
        ]);
    }

    [Fact]
    public void RenderHuman_keeps_the_header_for_a_lone_tcpip_resource()
    {
        var scan = ScanOf(Discovered("TCPIP0::192.168.3.10::inst0::INSTR"));

        var lines = VisaScanCommand.RenderHuman(scan);

        lines.ShouldBe(["[1] 192.168.3.10", "      TCPIP0::192.168.3.10::inst0::INSTR"]);
    }

    [Fact]
    public void RenderHuman_reports_an_empty_scan()
    {
        VisaScanCommand.RenderHuman(new ScanResult([])).ShouldBe(["(no resources discovered)"]);
    }

    [Fact]
    public void RenderHuman_escapes_an_identity_a_peer_sent()
    {
        var scan = ScanOf(
            Discovered(
                "TCPIP::10.0.0.9::5025::SOCKET",
                idn: "ACME\u001b[2J\r\nerror: forged\u202e",
                detail: "probe\u001b]0;t\u0007"
            )
        );

        VisaScanCommand
            .RenderHuman(scan)
            .ShouldBe([
                "[1] 10.0.0.9",
                "      TCPIP0::10.0.0.9::5025::SOCKET   [ACME\\u001B[2J\\u000D\\u000Aerror: forged\\u202E]   (probe\\u001B]0;t\\u0007)",
            ]);
    }

    [Fact]
    public void RenderHuman_clips_a_long_identity()
    {
        var idn = new string('A', 5000);

        var lines = VisaScanCommand.RenderHuman(
            ScanOf(Discovered("TCPIP::10.0.0.9::5025::SOCKET", idn: idn))
        );

        lines[^1].ShouldEndWith($"[{new string('A', 200)}… (5000 chars)]");
    }

    [Fact]
    public void RenderHuman_clips_a_long_detail()
    {
        var detail = new string('D', 5000);

        var lines = VisaScanCommand.RenderHuman(
            ScanOf(Discovered("TCPIP::10.0.0.9::5025::SOCKET", detail: detail))
        );

        lines[^1].ShouldEndWith($"({new string('D', 200)}… (5000 chars))");
    }

    private static ScanResult ScanOf(params DiscoveredResource[] resources) => new([.. resources]);

    private static DiscoveredResource Discovered(
        string raw,
        string? idn = null,
        string? detail = null
    ) => new(VisaResource.Parse(raw).ShouldBeOk(), idn, detail);

    [Theory]
    [InlineData("TCPIP0::host::hislip0::INSTR")]
    [InlineData("TCPIP1::10.0.0.5::inst0::INSTR")]
    [InlineData("USB0::0x1234::0x5678::SN123::INSTR")]
    [InlineData("GPIB0::17::INSTR")]
    [InlineData("GPIB0::17::5::INSTR")]
    public void FormatResource_round_trips_through_parse(string raw)
    {
        var parsed = VisaResource.Parse(raw).ShouldBeOk();
        var rendered = VisaScanCommand.FormatResource(parsed);
        rendered.ShouldBe(raw);
        // And the rendered value must itself parse back to the same VO.
        VisaResource.Parse(rendered).ShouldBeOk().ShouldBe(parsed);
    }
}
