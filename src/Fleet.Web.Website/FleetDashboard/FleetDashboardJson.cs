using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Serialises the dashboard for the page's JSON island, which the interactive map and live refresh read.
/// </summary>
/// <remarks>
/// Only what the front-end shows is included: no VIN and no editor images. <c>text</c> holds the display
/// strings of each card, so the live refresh can update a card without formatting anything itself. The default encoder escapes
/// <c>&lt;</c> and <c>&gt;</c>, so the result is safe inside a <c>&lt;script type="application/json"&gt;</c> element.
/// </remarks>
public static class FleetDashboardJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static string Serialize(FleetDashboardModel model)
        => JsonSerializer.Serialize(new
        {
            summary = model.Summary,
            vehicles = model.Vehicles.Select(v => new
            {
                id = v.Key,
                name = v.Name,
                licensePlate = v.LicensePlate,
                brand = v.Brand,
                stateOfChargeInPercent = v.StateOfChargeInPercent,
                batteryLevel = v.BatteryLevel,
                remainingRangeInKm = v.RemainingRangeInKm,
                chargingState = v.ChargingState,
                chargingStateLabel = v.ChargingStateLabel,
                isCharging = v.IsCharging,
                chargePowerInKw = v.ChargePowerInKw,
                remainingTimeToFullyChargedInMinutes = v.RemainingTimeToFullyChargedInMinutes,
                latitude = v.Latitude,
                longitude = v.Longitude,
                formattedAddress = v.FormattedAddress,
                reportedAt = v.ReportedAt,
                text = v.Text,
            }),
        }, Options);
}
