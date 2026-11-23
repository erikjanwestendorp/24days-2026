namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Everything the Fleet page renders: the summary and one card per car.
/// </summary>
public sealed record FleetDashboardModel
{
    /// <summary>Key of the Fleet page; identifies it to the live refresh endpoint.</summary>
    public Guid FleetKey { get; init; }

    public required FleetSummary Summary { get; init; }

    /// <summary>The cars, ordered by name.</summary>
    public required IReadOnlyList<VehicleCard> Vehicles { get; init; }
}

/// <summary>
/// Totals over the whole fleet. Averages and totals only include cars that reported the value.
/// </summary>
public sealed record FleetSummary
{
    public required int VehicleCount { get; init; }

    public required int ChargingCount { get; init; }

    /// <summary>Cars below the low battery threshold.</summary>
    public required int LowBatteryCount { get; init; }

    /// <summary>Average state of charge, rounded; <c>null</c> when no car reported it.</summary>
    public int? AverageStateOfChargeInPercent { get; init; }

    /// <summary>Sum of the remaining range of the cars that reported it.</summary>
    public required int TotalRemainingRangeInKm { get; init; }

    /// <summary>The most recent moment a car reported its state, in the dashboard's time zone.</summary>
    public DateTimeOffset? LastReportedAt { get; init; }

    /// <summary><see cref="LastReportedAt"/> as display text, e.g. "24 Nov, 09:30".</summary>
    public string? LastReportedAtText { get; init; }
}
