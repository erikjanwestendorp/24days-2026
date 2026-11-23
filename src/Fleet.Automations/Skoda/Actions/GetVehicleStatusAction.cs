using Fleet.Automations.Connections;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Connections;
using Fleet.Automations.Skoda.Client;
using Fleet.Automations.Skoda.Connections;

namespace Fleet.Automations.Skoda.Actions;

[Action(
    "community.automate.skoda.getVehicleStatus",
    "Get Vehicle Status",
    Group = "Skoda",
    Icon = "icon-skoda",
    ConnectionTypeAlias = SkodaConstants.ConnectionTypeAlias)]
public class GetVehicleStatusAction(ActionInfrastructure infrastructure, ISkodaClient client, IConnectionService connectionService) : ActionBase<GetVehicleStatusSettings, GetVehicleStatusOutput>(infrastructure)
{
    public override async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        // Fleet addition: a bound Connection setting takes precedence over the step's connection.
        var actionSettings = context.GetSettings<GetVehicleStatusSettings>();
        var connection = string.IsNullOrWhiteSpace(actionSettings.Connection)
            ? context.Connection ?? throw new InvalidOperationException("A Škoda connection is required.")
            : await ConnectionBindingResolver.ResolveAsync(
                connectionService,
                actionSettings.Connection,
                SkodaConstants.ConnectionTypeAlias,
                context.ExecutionContext,
                cancellationToken);
        var settings = connection.GetSettings<SkodaConnectionSettings>();

        var response = await client.GetVehicleAsync(settings.ApiKey, settings.Vin, cancellationToken);
        var vehicle = response.Vehicle;

        return Success(new GetVehicleStatusOutput
        {
            Vin = vehicle.Vin,
            Name = vehicle.Name,
            LicensePlate = vehicle.LicensePlate,
            MileageInKm = vehicle.Odometer?.MileageInKm,
            StateOfChargeInPercent = vehicle.Charging?.Status?.Battery?.StateOfChargeInPercent,
            RemainingCruisingRangeInMeters = vehicle.Charging?.Status?.Battery?.RemainingCruisingRangeInMeters,
            ChargingState = vehicle.Charging?.Status?.State,
            AirConditioningState = vehicle.AirConditioning?.State,
            ParkingState = vehicle.ParkingPosition?.State,
            Latitude = vehicle.ParkingPosition?.GpsCoordinates?.Latitude,
            Longitude = vehicle.ParkingPosition?.GpsCoordinates?.Longitude,
            FormattedAddress = vehicle.ParkingPosition?.FormattedAddress,
            // Fleet additions: the car image (Škoda's render) for the dashboard, charging details, and when the car
            // last reported its state (charging data first, the odometer as fallback).
            VehicleImageUrl = vehicle.RenderUrl?.ToString(),
            ChargePowerInKw = vehicle.Charging?.Status?.ChargePowerInKw,
            ChargeType = vehicle.Charging?.Status?.ChargeType,
            RemainingTimeToFullyChargedInMinutes = vehicle.Charging?.Status?.RemainingTimeToFullyChargedInMinutes,
            CarCapturedTimestamp = vehicle.Charging?.CarCapturedTimestamp ?? vehicle.Odometer?.CarCapturedTimestamp,
            // The API leaves out "errors" (or sends null) when there are none.
            Errors = (response.Errors ?? [])
                .Select(x => new VehicleErrorOutput
                {
                    Type = x.Type,
                    Description = x.Description
                })
                .ToArray()
        });
    }
}