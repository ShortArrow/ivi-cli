using IviCli.Domain.Scpi;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Domain.Tests.Scpi;

/// <summary>A SCPI command may be exactly as long as its maximum, and no longer.</summary>
public sealed class ScpiCommandTests
{
    [Fact]
    public void A_command_at_the_maximum_length_is_accepted()
    {
        var raw = new string('A', ScpiCommand.MaxLength);

        ScpiCommand.From(raw).ShouldBeOk().Value.ShouldBe(raw);
    }

    [Fact]
    public void A_command_over_the_maximum_length_is_rejected()
    {
        ScpiCommand
            .From(new string('A', ScpiCommand.MaxLength + 1))
            .ShouldBeError()
            .ShouldBeOfType<InvalidScpiCommand>();
    }
}
