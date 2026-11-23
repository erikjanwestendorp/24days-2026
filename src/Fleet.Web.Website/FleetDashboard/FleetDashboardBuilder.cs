using Fleet.Data.ContentTypes;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Turns published Vehicle nodes into the <see cref="FleetDashboardModel"/>.
/// </summary>
/// <remarks>
/// Vehicle properties use Label data types, whose models return <c>0</c> or <see cref="DateTime.MinValue"/>
/// for an empty value. Every property is therefore checked with <see cref="IPublishedProperty.HasValue"/>
/// first, so "unknown" never shows up as zero.
/// </remarks>
public sealed class FleetDashboardBuilder
{
    // Charging states that mean energy is flowing into the battery right now.
    private static readonly HashSet<string> ChargingStates = new(StringComparer.OrdinalIgnoreCase) { "CHARGING" };

    private readonly FleetDashboardOptions _options;
    private readonly TimeZoneInfo _timeZone;

    public FleetDashboardBuilder(IOptions<FleetDashboardOptions> options)
    {
        _options = options.Value;
        _timeZone = TimeZoneInfo.TryFindSystemTimeZoneById(_options.TimeZone, out var timeZone)
            ? timeZone
            : TimeZoneInfo.Utc;
    }

    public FleetDashboardModel Build(IEnumerable<Vehicle> vehicles)
    {
        var cards = vehicles
            .Select(CreateCard)
            .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var statesOfCharge = cards.Where(c => c.StateOfChargeInPercent.HasValue).Select(c => c.StateOfChargeInPercent!.Value).ToList();
        var reportedAt = cards.Where(c => c.ReportedAt.HasValue).Select(c => c.ReportedAt!.Value).ToList();

        return new FleetDashboardModel
        {
            Vehicles = cards,
            Summary = new FleetSummary
            {
                VehicleCount = cards.Count,
                ChargingCount = cards.Count(c => c.IsCharging),
                LowBatteryCount = cards.Count(c => c.BatteryLevel == BatteryLevel.Low),
                AverageStateOfChargeInPercent = statesOfCharge.Count > 0
                    ? (int)Math.Round(statesOfCharge.Average(), MidpointRounding.AwayFromZero)
                    : null,
                TotalRemainingRangeInKm = cards.Sum(c => c.RemainingRangeInKm ?? 0),
                LastReportedAt = reportedAt.Count > 0 ? reportedAt.Max() : null,
            },
        };
    }

    private VehicleCard CreateCard(Vehicle vehicle)
    {
        var stateOfCharge = Has(vehicle, "stateOfChargeInPercent") ? Math.Clamp(vehicle.StateOfChargeInPercent, 0, 100) : (int?)null;
        var chargingState = Text(vehicle, "chargingState", vehicle.ChargingState);

        return new VehicleCard
        {
            Key = vehicle.Key,
            Name = string.IsNullOrWhiteSpace(vehicle.Name) ? "Vehicle" : vehicle.Name,
            LicensePlate = Text(vehicle, "licensePlate", vehicle.LicensePlate),
            Brand = Text(vehicle, "brand", vehicle.Brand),
            Image = Has(vehicle, "image") ? vehicle.Image : null,
            ExternalImageUrl = Text(vehicle, "vehicleImageUrl", vehicle.VehicleImageUrl),
            MileageInKm = Has(vehicle, "mileageInKm") ? vehicle.MileageInKm : null,
            StateOfChargeInPercent = stateOfCharge,
            BatteryLevel = GetBatteryLevel(stateOfCharge),
            RemainingRangeInKm = Has(vehicle, "remainingRangeInKm") ? vehicle.RemainingRangeInKm : null,
            ChargingState = chargingState,
            ChargingStateLabel = ToLabel(chargingState),
            IsCharging = chargingState is not null && ChargingStates.Contains(chargingState),
            ChargeType = Text(vehicle, "chargeType", vehicle.ChargeType),
            ChargePowerInKw = Has(vehicle, "chargePowerInKw") ? vehicle.ChargePowerInKw : null,
            RemainingTimeToFullyChargedInMinutes = Has(vehicle, "remainingTimeToFullyChargedInMinutes")
                ? vehicle.RemainingTimeToFullyChargedInMinutes
                : null,
            Latitude = Has(vehicle, "latitude") ? vehicle.Latitude : null,
            Longitude = Has(vehicle, "longitude") ? vehicle.Longitude : null,
            FormattedAddress = Text(vehicle, "formattedAddress", vehicle.FormattedAddress),
            ReportedAt = Has(vehicle, "carCapturedTimestamp") ? ToLocal(vehicle.CarCapturedTimestamp)
                : Has(vehicle, "lastUpdated") ? ToLocal(vehicle.LastUpdated)
                : null,
        };
    }

    private BatteryLevel GetBatteryLevel(int? stateOfCharge) => stateOfCharge switch
    {
        null => BatteryLevel.Unknown,
        var soc when soc < _options.LowBatteryThresholdInPercent => BatteryLevel.Low,
        var soc when soc < _options.HighBatteryThresholdInPercent => BatteryLevel.Medium,
        _ => BatteryLevel.High,
    };

    // Snapshots are stored in UTC; the database does not keep the DateTimeKind.
    private DateTimeOffset ToLocal(DateTime utc)
        => TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), _timeZone);

    private static bool Has(IPublishedContent content, string alias)
        => content.GetProperty(alias)?.HasValue() == true;

    private static string? Text(IPublishedContent content, string alias, string? value)
        => Has(content, alias) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    /// <summary>
    /// Turns a state code such as <c>READY_FOR_CHARGING</c> into "Ready for charging".
    /// </summary>
    internal static string? ToLabel(string? state)
    {
        if (string.IsNullOrWhiteSpace(state))
        {
            return null;
        }

        var words = state.Trim().Replace('_', ' ').ToLowerInvariant();
        return char.ToUpperInvariant(words[0]) + words[1..];
    }
}
