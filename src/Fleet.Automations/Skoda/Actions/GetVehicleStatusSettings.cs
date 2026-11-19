using Umbraco.Automate.Core.Settings;

namespace Fleet.Automations.Skoda.Actions;

public sealed class GetVehicleStatusSettings
{
    // Fleet addition (not in the community package): run against a bound connection, until
    // https://github.com/umbraco/Umbraco.Automate/pull/599 adds connection bindings to steps.
    [Field(
        Label = "Connection",
        Description = "Optional. The ID of the Škoda connection to use, typically bound to `${ loop.item.id }` inside a For Each over Get Connections. Leave empty to use the step's connection.",
        SupportsBindings = true,
        BindingMustResolve = true,
        SortOrder = 0)]
    public string? Connection { get; set; }
}
