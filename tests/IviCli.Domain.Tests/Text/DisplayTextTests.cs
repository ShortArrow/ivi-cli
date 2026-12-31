using IviCli.Domain.Text;
using Shouldly;

namespace IviCli.Domain.Tests.Text;

public sealed class DisplayTextTests
{
    [Theory]
    [InlineData("bad\u001b[2J\r\nerror: forged", "bad\\u001B[2J\\u000D\\u000Aerror: forged")]
    [InlineData("a\u0000b\u007Fc\u0085d\u009Be", "a\\u0000b\\u007Fc\\u0085d\\u009Be")]
    [InlineData(
        "a\u202Eb\u2028c\u2029d\u200Be\u2066f",
        "a\\u202Eb\\u2028c\\u2029d\\u200Be\\u2066f"
    )]
    [InlineData("a\U000E0001b", "a\\U000E0001b")]
    public void Control_format_separator_and_lone_surrogate_characters_are_escaped(
        string text,
        string shown
    ) => DisplayText.Clip(text).ShouldBe(shown);

    [Fact]
    public void Lone_surrogates_are_escaped()
    {
        DisplayText.Clip("a\uD800b").ShouldBe("a\\uD800b");
        DisplayText.Clip("a\uD83D").ShouldBe("a\\uD83D");
        DisplayText.Clip("\uDE00a").ShouldBe("\\uDE00a");
    }

    [Fact]
    public void Letters_and_a_surrogate_pair_outside_the_basic_plane_are_kept() =>
        DisplayText.Clip("温度 \U0001F600 \\x1B").ShouldBe("温度 \U0001F600 \\x1B");

    [Fact]
    public void Text_of_exactly_the_kept_length_is_shown_whole()
    {
        var text = new string('a', DisplayText.Kept);
        DisplayText.Clip(text).ShouldBe(text);
    }

    [Fact]
    public void Longer_text_keeps_its_start_and_names_its_length()
    {
        var text = new string('a', DisplayText.Kept + 1);
        DisplayText
            .Clip(text)
            .ShouldBe($"{new string('a', DisplayText.Kept)}… ({DisplayText.Kept + 1} chars)");
    }

    [Fact]
    public void A_megabyte_of_escape_characters_stays_short()
    {
        var shown = DisplayText.Clip(new string('\u001b', 1024 * 1024));
        shown.ShouldBe(
            $"{string.Concat(Enumerable.Repeat("\\u001B", DisplayText.Kept))}… (1048576 chars)"
        );
    }

    [Fact]
    public void A_surrogate_pair_is_not_split_at_the_clip()
    {
        var text = new string('a', DisplayText.Kept - 1) + "\U0001F600" + "b";
        DisplayText
            .Clip(text)
            .ShouldBe($"{new string('a', DisplayText.Kept - 1)}… ({text.Length} chars)");
    }

    [Fact]
    public void Escape_does_not_shorten()
    {
        var text = new string('a', DisplayText.Kept) + "\u001b";
        DisplayText.Escape(text).ShouldBe(new string('a', DisplayText.Kept) + "\\u001B");
    }

    [Fact]
    public void Text_clipped_for_a_log_shows_as_clip_does()
    {
        var text = new string('\u001b', 5000);
        DisplayText.ClipForLog(text).ToString().ShouldBe(DisplayText.Clip(text));
    }

    [Fact]
    public void The_kept_length_is_two_hundred() => DisplayText.Kept.ShouldBe(200);
}
