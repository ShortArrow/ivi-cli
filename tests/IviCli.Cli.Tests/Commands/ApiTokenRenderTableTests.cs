using System.Collections.Immutable;
using IviCli.Cli.Commands;
using IviCli.Domain.Auth;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

/// <summary>The token table shows a label of up to 20 characters whole.</summary>
public sealed class ApiTokenRenderTableTests
{
    [Fact]
    public void A_label_of_exactly_twenty_characters_is_shown_whole()
    {
        var label = new string('L', 20);
        var writer = new StringWriter();

        ApiTokenCommand.RenderTable([Token(label)], writer);

        writer.ToString().ShouldContain(label);
        writer.ToString().ShouldNotContain("…");
    }

    [Fact]
    public void A_label_of_twenty_one_characters_is_cut_to_nineteen_and_an_ellipsis()
    {
        var writer = new StringWriter();

        ApiTokenCommand.RenderTable([Token(new string('L', 21))], writer);

        writer.ToString().ShouldContain(new string('L', 19) + "…");
        writer.ToString().ShouldNotContain(new string('L', 20));
    }

    private static ApiToken Token(string label) =>
        new(
            Id: "abc",
            HashHex: "00",
            Label: label,
            CreatedAt: DateTimeOffset.UnixEpoch,
            LastUsedAt: null,
            Scopes: ImmutableArray<string>.Empty
        );
}
