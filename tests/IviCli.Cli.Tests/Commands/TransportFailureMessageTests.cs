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
            "VXI-11 query failed: VXI-11 answer of 16777217 bytes exceeds the 16777216-byte limit"
        );

        TransportFailureMessage
            .For("query", inner)
            .ShouldBe(
                "error: transport failure during query: VXI-11 query failed: VXI-11 answer of 16777217 bytes exceeds the 16777216-byte limit."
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
            .ShouldBe(
                "error: transport failure during query: bad\\u001B[2J\\u000D\\u000Aerror: forged."
            );
    }

    [Fact]
    public void Bidi_overrides_and_line_separators_in_a_reason_are_escaped()
    {
        TransportFailureMessage
            .For("read", new TransportDisconnected("a\u202Eb\u2028c\u2029d\u200Be"))
            .ShouldBe("error: transport failure during read: a\\u202Eb\\u2028c\\u2029d\\u200Be.");
    }

    [Fact]
    public void A_format_character_outside_the_basic_plane_is_escaped_whole()
    {
        TransportFailureMessage
            .For("read", new TransportDisconnected("a\U000E0001b"))
            .ShouldBe("error: transport failure during read: a\\U000E0001b.");
    }

    [Fact]
    public void A_lone_surrogate_in_a_reason_is_escaped()
    {
        TransportFailureMessage
            .For("read", new TransportDisconnected("a\uD800b"))
            .ShouldBe("error: transport failure during read: a\\uD800b.");
    }

    [Fact]
    public void A_loss_without_a_reason_keeps_the_plain_line()
    {
        TransportFailureMessage
            .For("query", new TransportDisconnected(""))
            .ShouldBe("error: transport failure during query.");
    }

    [Theory]
    [InlineData(".")]
    [InlineData("...")]
    [InlineData(" ")]
    [InlineData(". .")]
    [InlineData("... ...")]
    [InlineData(".\u00A0.\u3000")]
    public void A_reason_of_only_full_stops_or_spaces_keeps_the_plain_line(string reason)
    {
        TransportFailureMessage
            .For("query", new TransportDisconnected(reason))
            .ShouldBe("error: transport failure during query.");
    }

    [Fact]
    public void A_high_surrogate_ending_a_reason_is_escaped()
    {
        TransportFailureMessage
            .For("read", new TransportDisconnected("a\uD83D"))
            .ShouldBe("error: transport failure during read: a\\uD83D.");
    }

    [Fact]
    public void Letters_and_a_surrogate_pair_outside_the_basic_plane_are_kept()
    {
        TransportFailureMessage
            .For("read", new TransportDisconnected("温度 \U0001F600"))
            .ShouldBe("error: transport failure during read: 温度 \U0001F600.");
    }

    [Fact]
    public void A_null_reason_keeps_the_plain_line()
    {
        TransportFailureMessage
            // nullable-escape: a plugin backend can still pass a null reason at run time.
            .For("query", new TransportDisconnected(null!))
            .ShouldBe("error: transport failure during query.");
    }

    [Fact]
    public void A_long_reason_is_clipped_with_its_length()
    {
        var reason = new string('\u001b', 1024 * 1024);
        TransportFailureMessage
            .For("query", new TransportDisconnected(reason))
            .ShouldBe(
                $"error: transport failure during query: {string.Concat(Enumerable.Repeat("\\u001B", 200))}… (1048576 chars)."
            );
    }

    [Fact]
    public void A_timeout_keeps_the_plain_line()
    {
        TransportFailureMessage
            .For("write", new TransportTimeout(TimeSpan.FromSeconds(1)))
            .ShouldBe("error: transport failure during write.");
    }
}
