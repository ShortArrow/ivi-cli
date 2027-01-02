using IviCli.Application.Mock;
using IviCli.Domain.Visa;

namespace IviCli.Cli.Commands;

/// <summary>Says which devices keep a scenario from being removed and how to free it.</summary>
public static class ScenarioInUseMessage
{
    /// <summary>Returns the console line.</summary>
    public static string For(RemoveScenarioInUse error) =>
        $"error: scenario '{error.Name.Value}' was kept, because it simulates "
        + string.Join("; ", error.Uses.Select(Describe))
        + "."
        + (
            Environment.GetEnvironmentVariable("IVICLI_SCENARIO") == error.Name.Value
                ? " First unset IVICLI_SCENARIO, which binds it again on every command."
                : ""
        );

    private static string Describe(ScenarioUse use)
    {
        var device = use.Device.Value;
        if (use.IsServed)
        {
            return $"{device}: stop its server and run `ivicli mock unserve {device}` first";
        }
        var free = $"run `ivicli mock scenario deactivate --for {device}` first";
        return use.Resource is null or VisaResource.Mock
            ? $"{device}: {free}"
            : $"{device}: {free}; {device} then reaches {use.Resource.ToCanonical()}";
    }
}
