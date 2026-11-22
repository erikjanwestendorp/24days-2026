namespace Fleet.Automations.Vehicles;

/// <summary>
/// Aliases of the <c>vehicle</c> document type (see the Data model section in the README and
/// <c>uSync/v17/ContentTypes/vehicle.config</c>).
/// </summary>
internal static class VehicleDocument
{
    public const string ContentTypeAlias = "vehicle";

    public const string Vin = "vin";
    public const string LicensePlate = "licensePlate";
    public const string Brand = "brand";
    public const string MileageInKm = "mileageInKm";
    public const string VehicleImageUrl = "vehicleImageUrl";

    /// <summary>Set by editors only; the snapshot never writes it.</summary>
    public const string Image = "image";

    public const string StateOfChargeInPercent = "stateOfChargeInPercent";
    public const string RemainingRangeInKm = "remainingRangeInKm";
    public const string ChargingState = "chargingState";
    public const string ChargeType = "chargeType";
    public const string ChargePowerInKw = "chargePowerInKw";
    public const string RemainingTimeToFullyChargedInMinutes = "remainingTimeToFullyChargedInMinutes";

    public const string Latitude = "latitude";
    public const string Longitude = "longitude";
    public const string FormattedAddress = "formattedAddress";

    public const string ConnectionTypeAlias = "connectionTypeAlias";
    public const string CarCapturedTimestamp = "carCapturedTimestamp";
    public const string LastUpdated = "lastUpdated";
}
