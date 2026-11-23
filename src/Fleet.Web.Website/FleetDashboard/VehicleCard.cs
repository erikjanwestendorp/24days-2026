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

    public bool HasLocation => Latitude.HasValue && Longitude.HasValue;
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
