using IviCli.Domain.Mock;
using IviCli.TestKit;
using Shouldly;

namespace IviCli.Domain.Tests.Mock;

/// <summary>A scenario or scene name may be exactly as long as its maximum, and no longer.</summary>
public sealed class NameLengthTests
{
    private static string OfLength(int length) => "a" + new string('b', length - 1);

    [Fact]
    public void A_scenario_name_at_the_maximum_length_is_accepted()
    {
        ScenarioName
            .From(OfLength(ScenarioName.MaxLength))
            .ShouldBeOk()
            .Value.Length.ShouldBe(ScenarioName.MaxLength);
    }

    [Fact]
    public void A_scenario_name_over_the_maximum_length_is_rejected()
    {
        ScenarioName
            .From(OfLength(ScenarioName.MaxLength + 1))
            .ShouldBeError()
            .ShouldBeOfType<InvalidScenarioNameFormat>();
    }

    [Fact]
    public void A_scene_name_at_the_maximum_length_is_accepted()
    {
        SceneName
            .From(OfLength(SceneName.MaxLength))
            .ShouldBeOk()
            .Value.Length.ShouldBe(SceneName.MaxLength);
    }

    [Fact]
    public void A_scene_name_over_the_maximum_length_is_rejected()
    {
        SceneName.From(OfLength(SceneName.MaxLength + 1)).ShouldBeError();
    }
}
