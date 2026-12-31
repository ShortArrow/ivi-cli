using IviCli.Application.Scripting;
using IviCli.Cli.Commands;
using Shouldly;

namespace IviCli.Cli.Tests.Commands;

public sealed class VisaScriptErrorLineTests
{
    [Fact]
    public void An_assert_failure_escapes_and_clips_the_response()
    {
        var actual = "1.0\u001b[2J\r\nerror: forged" + new string('x', 300);

        VisaScriptCommand
            .UserFacingMessage(new ScriptDeviceAssertFailure(3, "^OK$", actual))
            .ShouldBe(
                $"error: assert /^OK$/ failed on line 3 (actual: 1.0\\u001B[2J\\u000D\\u000Aerror: forged{new string('x', 200 - 22)}… ({actual.Length} chars))."
            );
    }

    [Fact]
    public void A_values_failure_escapes_the_reason_and_the_response()
    {
        VisaScriptCommand
            .UserFacingMessage(
                new ScriptDeviceValuesFailure(4, "{f}", "slot 1: '\u202e1'", "\u202e1\u2028")
            )
            .ShouldBe(
                "error: values {f} failed on line 4: slot 1: '\\u202E1' (response: \\u202E1\\u2028)."
            );
    }
}
