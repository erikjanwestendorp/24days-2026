namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Settings for the Fleet dashboard, bound from <c>Fleet:Dashboard</c>.
/// </summary>
public sealed class FleetDashboardOptions
{
    public const string SectionName = "Fleet:Dashboard";

    /// <summary>
    /// Time zone (IANA or Windows ID) in which times are shown. Snapshots are stored in UTC.
    /// </summary>
    public string TimeZone { get; set; } = "Europe/Amsterdam";

    /// <summary>
    /// Culture for numbers and dates on the dashboard. Fixed, so the page and the live refresh endpoint
    /// (which has no page culture) format alike.
    /// </summary>
    public string Culture { get; set; } = "en-US";

    /// <summary>Below this state of charge (%) a car counts as low.</summary>
    public int LowBatteryThresholdInPercent { get; set; } = 20;

    /// <summary>From this state of charge (%) a car counts as high.</summary>
    public int HighBatteryThresholdInPercent { get; set; } = 50;
}
