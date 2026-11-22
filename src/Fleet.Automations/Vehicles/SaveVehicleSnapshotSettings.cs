using Umbraco.Automate.Core.Settings;

namespace Fleet.Automations.Vehicles;

/// <summary>
/// Settings for <see cref="SaveVehicleSnapshotAction"/>. The vehicle fields are brand-neutral
/// strings, so any "get vehicle status" step can feed them through bindings, e.g.
/// <c>${ steps.getVehicleStatus.stateOfChargeInPercent }</c>. Bindings resolve to text: numbers
/// in the invariant culture and dates as ISO 8601, which is how the action parses them.
/// </summary>
/// <remarks>
/// An empty field clears the property on the Vehicle node, so a value that is no longer reported
/// (e.g. the charge power once charging stops) does not linger.
/// </remarks>
public sealed class SaveVehicleSnapshotSettings
{
    private const string TargetGroup = "Target";
    private const string VehicleGroup = "Vehicle";
    private const string BatteryGroup = "Battery";
    private const string LocationGroup = "Location";

    [Field(
        Label = "Fleet node",
        Description = "The Fleet page the Vehicle nodes live under.",
        Group = TargetGroup,
        SortOrder = 0,
        EditorUiAlias = "Umb.PropertyEditorUi.DocumentPicker",
        EditorConfig = """[{ "alias": "validationLimit", "value": { "min": 1, "max": 1 } }]""")]
    public string? FleetNode { get; set; }

    [Field(
        Label = "Publish",
        Description = "Publish the Vehicle node after saving, so the site shows the new status.",
        Group = TargetGroup,
        SortOrder = 1,
        EditorUiAlias = "Umb.PropertyEditorUi.Toggle")]
    public bool Publish { get; set; } = true;

    [Field(
        Label = "VIN",
        Description = "Vehicle identification number: the unique key of the Vehicle node.",
        Group = VehicleGroup,
        SortOrder = 10,
        SupportsBindings = true,
        BindingMustResolve = true)]
    public string? Vin { get; set; }

    [Field(
        Label = "Name",
        Description = "Name of a new Vehicle node. Falls back to the license plate, then the VIN. An existing node keeps its name.",
        Group = VehicleGroup,
        SortOrder = 11,
        SupportsBindings = true)]
    public string? Name { get; set; }

    [Field(Label = "License plate", Group = VehicleGroup, SortOrder = 12, SupportsBindings = true)]
    public string? LicensePlate { get; set; }

    [Field(Label = "Brand", Description = "E.g. Škoda.", Group = VehicleGroup, SortOrder = 13, SupportsBindings = true)]
    public string? Brand { get; set; }

    [Field(
        Label = "Connection type",
        Description = "Where the data comes from, e.g. community.skoda.",
        Group = VehicleGroup,
        SortOrder = 14,
        SupportsBindings = true)]
    public string? ConnectionTypeAlias { get; set; }

    [Field(Label = "Mileage (km)", Group = VehicleGroup, SortOrder = 15, SupportsBindings = true)]
    public string? MileageInKm { get; set; }

    [Field(
        Label = "Vehicle image URL",
        Description = "The manufacturer's image of the car. An image an editor picks on the node takes precedence.",
        Group = VehicleGroup,
        SortOrder = 16,
        SupportsBindings = true)]
    public string? VehicleImageUrl { get; set; }

    [Field(
        Label = "Reported by car at",
        Description = "When the car reported this state (ISO 8601).",
        Group = VehicleGroup,
        SortOrder = 17,
        SupportsBindings = true)]
    public string? CarCapturedTimestamp { get; set; }

    [Field(Label = "State of charge (%)", Group = BatteryGroup, SortOrder = 20, SupportsBindings = true)]
    public string? StateOfChargeInPercent { get; set; }

    [Field(
        Label = "Remaining range (m)",
        Description = "In meters, as the manufacturers' APIs report it. Stored in km.",
        Group = BatteryGroup,
        SortOrder = 21,
        SupportsBindings = true)]
    public string? RemainingRangeInMeters { get; set; }

    [Field(Label = "Charging state", Group = BatteryGroup, SortOrder = 22, SupportsBindings = true)]
    public string? ChargingState { get; set; }

    [Field(Label = "Charge type", Group = BatteryGroup, SortOrder = 23, SupportsBindings = true)]
    public string? ChargeType { get; set; }

    [Field(Label = "Charge power (kW)", Group = BatteryGroup, SortOrder = 24, SupportsBindings = true)]
    public string? ChargePowerInKw { get; set; }

    [Field(Label = "Time to fully charged (min)", Group = BatteryGroup, SortOrder = 25, SupportsBindings = true)]
    public string? RemainingTimeToFullyChargedInMinutes { get; set; }

    [Field(Label = "Latitude", Group = LocationGroup, SortOrder = 30, SupportsBindings = true)]
    public string? Latitude { get; set; }

    [Field(Label = "Longitude", Group = LocationGroup, SortOrder = 31, SupportsBindings = true)]
    public string? Longitude { get; set; }

    [Field(Label = "Address", Group = LocationGroup, SortOrder = 32, SupportsBindings = true)]
    public string? FormattedAddress { get; set; }
}
