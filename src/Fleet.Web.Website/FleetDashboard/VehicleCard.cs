using Umbraco.Cms.Core.Models;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// One car on the Fleet dashboard. Unknown values are <c>null</c>, never zero.
/// </summary>
public sealed record VehicleCard
{
    /// <summary>Key of the Vehicle node; the stable ID for the front-end.</summary>
    public required Guid Key { get; init; }

    public required string Name { get; init; }

    public string? LicensePlate { get; init; }

    public string? Brand { get; init; }

    /// <summary>The image chosen by an editor; takes precedence over <see cref="ExternalImageUrl"/>.</summary>
    public MediaWithCrops? Image { get; init; }

    /// <summary>The manufacturer's render of the car (an image URL, not a page).</summary>
    public string? ExternalImageUrl { get; init; }

    public int? MileageInKm { get; init; }

    public int? StateOfChargeInPercent { get; init; }

    public BatteryLevel BatteryLevel { get; init; }

    public int? RemainingRangeInKm { get; init; }

    /// <summary>The state as reported by the manufacturer, e.g. <c>READY_FOR_CHARGING</c>.</summary>
    public string? ChargingState { get; init; }

    /// <summary><see cref="ChargingState"/> as readable text, e.g. "Ready for charging".</summary>
    public string? ChargingStateLabel { get; init; }

    public bool IsCharging { get; init; }

    public string? ChargeType { get; init; }

    public decimal? ChargePowerInKw { get; init; }

    public int? RemainingTimeToFullyChargedInMinutes { get; init; }

    public decimal? Latitude { get; init; }

    public decimal? Longitude { get; init; }

    public string? FormattedAddress { get; init; }

    /// <summary>When the car last reported its state, in the dashboard's time zone.</summary>
    public DateTimeOffset? ReportedAt { get; init; }

    /// <summary>The values as display text, shared by the card and the live refresh.</summary>
    public VehicleCardText Text { get; init; } = VehicleCardText.Empty;

    public bool HasLocation => Latitude.HasValue && Longitude.HasValue;
}

/// <summary>
/// Display text of a vehicle card. Formatted once on the server, so the Razor card and the live refresh
/// (which updates the card in place) always show the same strings.
/// </summary>
/// <param name="StateOfCharge">"66 %", or "Battery level unknown".</param>
/// <param name="Range">"268 km", or "Unknown".</param>
/// <param name="Status">"Charging", or "Unknown".</param>
/// <param name="ChargingDetails">"7.2 kW, AC, full in 1 h 35 min" while charging, otherwise <c>null</c>.</param>
/// <param name="Location">The address, "Address unknown" (coordinates only) or "Unknown".</param>
/// <param name="Mileage">"12,345 km", or <c>null</c> when unknown.</param>
/// <param name="ReportedAt">"24 Nov, 09:30", or <c>null</c> when the car has not reported yet.</param>
public sealed record VehicleCardText(
    string StateOfCharge,
    string Range,
    string Status,
    string? ChargingDetails,
    string Location,
    string? Mileage,
    string? ReportedAt)
{
    public static readonly VehicleCardText Empty = new("Battery level unknown", "Unknown", "Unknown", null, "Unknown", null, null);
}

/// <summary>
/// Battery level band, used for colour and for the text next to it.
/// </summary>
public enum BatteryLevel
{
    Unknown,
    Low,
    Medium,
    High,
}
