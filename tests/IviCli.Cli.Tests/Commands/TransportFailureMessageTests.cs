using IviCli.Application.Backends;
using IviCli.Cli.Commands;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

public sealed class TransportFailureMessageTests
{
    [Fact]
    public void A_lost_connection_names_the_reason_with_its_numbers()
    {
        var inner = new TransportDisconnected(
            "VXI-11 device_read failed: VXI-11 reply of 16777217 bytes exceeds the 16777216-byte limit"
        );

        TransportFailureMessage
            .For("query", inner)
            .ShouldBe(
                "error: transport failure during query: VXI-11 device_read failed: VXI-11 reply of 16777217 bytes exceeds the 16777216-byte limit."
            );
    }

    [Fact]
    public void A_reason_ending_in_a_full_stop_is_not_doubled()
    {
        TransportFailureMessage
            .For("read", new TransportDisconnected("connect failed: refused."))
            .ShouldBe("error: transport failure during read: connect failed: refused.");
    }

    [Fact]
    public void Control_characters_in_a_reason_are_escaped()
    {
        TransportFailureMessage
            .For("query", new TransportDisconnected("bad\u001b[2J\r\nerror: forged"))
            .ShouldBe("error: transport failure during query: bad\\x1B[2J\\x0D\\x0Aerror: forged.");
    }

    [Fact]
    public void Bidi_overrides_and_line_separators_in_a_reason_are_escaped()
    {
        TransportFailureMessage
            .For("read", new TransportDisconnected("a\u202Eb\u2028c\u2029d\u200Be"))
            .ShouldBe("error: transport failure during read: a\\u202Eb\\u2028c\\u2029d\\u200Be.");
    }

    [Fact]
    public void A_timeout_keeps_the_plain_line()
    {
        TransportFailureMessage
            .For("write", new TransportTimeout(TimeSpan.FromSeconds(1)))
            .ShouldBe("error: transport failure during write.");
    }
}
