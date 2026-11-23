using System.Text.Json;
using Fleet.Automations.Connections;
using Json.Schema;
using Fleet.Automations.Skoda.Actions;
using Fleet.Automations.Skoda.Client;
using Fleet.Automations.Skoda.Client.Models;
using Fleet.Automations.Skoda.Connections;
using Moq;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Connections;
using Umbraco.Automate.Core.Execution;
using Umbraco.Automate.Core.Settings;
using static Fleet.Tests.Automations.AutomateTestData;

namespace Fleet.Tests.Automations;

/// <summary>
/// Covers the Fleet addition to the Škoda action: choosing the connection through the bound
/// Connection setting instead of the step's own connection.
/// </summary>
public class GetVehicleStatusActionTests
{
    private const string SkodaType = "community.skoda";

    private Mock<IConnectionService> _connectionService = null!;
    private Mock<ISkodaClient> _client = null!;
    private GetVehicleStatusAction _action = null!;

    private readonly Connection _stepVehicle = CreateConnection("Skoda - Step vehicle", SkodaType);
    private readonly Connection _boundVehicle = CreateConnection("Skoda - Bound vehicle", SkodaType);

    [SetUp]
    public void SetUp()
    {
        _connectionService = new Mock<IConnectionService>();
        _connectionService.Setup(s => s.GetConfiguredConnectionAsync(_boundVehicle.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateConfiguredConnection(_boundVehicle, new SkodaConnectionSettings { ApiKey = "bound-key", Vin = "BOUNDVIN" }));

        _client = new Mock<ISkodaClient>();
        _client.Setup(c => c.GetVehicleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, string vin, CancellationToken _) => CreateVehicleResponse(vin));

        _action = new GetVehicleStatusAction(
            new ActionInfrastructure(Mock.Of<IEditableModelResolver>()), _client.Object, _connectionService.Object);
    }

    [Test]
    public void ConnectionSetting_SupportsBindingsAndMustResolve()
    {
        var field = typeof(GetVehicleStatusSettings).GetProperty(nameof(GetVehicleStatusSettings.Connection))!
            .GetCustomAttributes(typeof(FieldAttribute), inherit: false).Cast<FieldAttribute>().Single();

        Assert.That(field.SupportsBindings, Is.True);
        Assert.That(field.BindingMustResolve, Is.True);
    }

    [Test]
    public async Task ExecuteAsync_WithoutConnectionSetting_UsesTheStepConnection()
    {
        var result = await ExecuteAsync(new GetVehicleStatusSettings());

        Assert.That(((GetVehicleStatusOutput)result.OutputData!).Vin, Is.EqualTo("STEPVIN"));
        _client.Verify(c => c.GetVehicleAsync("step-key", "STEPVIN", It.IsAny<CancellationToken>()), Times.Once);
        _connectionService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task ExecuteAsync_WithConnectionSetting_UsesTheBoundConnectionInsteadOfTheStepConnection()
    {
        var result = await ExecuteAsync(new GetVehicleStatusSettings { Connection = _boundVehicle.Id.ToString() });

        Assert.That(((GetVehicleStatusOutput)result.OutputData!).Vin, Is.EqualTo("BOUNDVIN"));
        _client.Verify(c => c.GetVehicleAsync("bound-key", "BOUNDVIN", It.IsAny<CancellationToken>()), Times.Once);
        _client.Verify(c => c.GetVehicleAsync("step-key", It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void ExecuteAsync_WithConnectionSettingOutsideTheWorkspace_FailsWithoutCallingTheApi()
    {
        var outsider = CreateConnection("Skoda - Other workspace", SkodaType);

        Assert.ThrowsAsync<ConnectionBindingException>(
            () => ExecuteAsync(new GetVehicleStatusSettings { Connection = outsider.Id.ToString() }));

        _client.VerifyNoOtherCalls();
    }

    [Test]
    public void OutputSchema_ExposesTheFleetFieldsForBindings()
    {
        var properties = _action.GetOutputSchema()!.GetKeyword<PropertiesKeyword>()!.Properties.Keys;

        Assert.That(properties, Is.SupersetOf(new[]
        {
            "vehicleImageUrl", "chargePowerInKw", "chargeType", "remainingTimeToFullyChargedInMinutes", "carCapturedTimestamp",
        }));
    }

    [Test]
    public async Task ExecuteAsync_ChargingVehicle_MapsRenderAndChargingDetails()
    {
        _client.Setup(c => c.GetVehicleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Deserialize(ChargingVehicleJson));

        var output = (GetVehicleStatusOutput)(await ExecuteAsync(new GetVehicleStatusSettings())).OutputData!;

        Assert.Multiple(() =>
        {
            Assert.That(output.VehicleImageUrl, Is.EqualTo("https://ip-modcwp.azureedge.net/enyaq/render.png"));
            Assert.That(output.StateOfChargeInPercent, Is.EqualTo(64));
            Assert.That(output.ChargingState, Is.EqualTo("CHARGING"));
            Assert.That(output.ChargePowerInKw, Is.EqualTo(10.5));
            Assert.That(output.ChargeType, Is.EqualTo("AC"));
            Assert.That(output.RemainingTimeToFullyChargedInMinutes, Is.EqualTo(95));
            Assert.That(output.CarCapturedTimestamp, Is.EqualTo(DateTimeOffset.Parse("2026-11-19T08:15:00Z")));
        });
    }

    [Test]
    public async Task ExecuteAsync_VehicleWithoutChargingData_LeavesChargingEmptyAndUsesTheOdometerTimestamp()
    {
        _client.Setup(c => c.GetVehicleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Deserialize(ParkedVehicleWithoutChargingJson));

        var output = (GetVehicleStatusOutput)(await ExecuteAsync(new GetVehicleStatusSettings())).OutputData!;

        Assert.Multiple(() =>
        {
            Assert.That(output.ChargePowerInKw, Is.Null);
            Assert.That(output.ChargeType, Is.Null);
            Assert.That(output.RemainingTimeToFullyChargedInMinutes, Is.Null);
            Assert.That(output.CarCapturedTimestamp, Is.EqualTo(DateTimeOffset.Parse("2026-11-18T17:40:00Z")));
        });
    }

    // BUG-01: the API leaves out "errors" (or sends null) when there are none; the action failed with
    // "Value cannot be null. (Parameter 'source')".
    [TestCase("")]
    [TestCase(""","errors": null""")]
    public async Task ExecuteAsync_ResponseWithoutErrors_ReturnsAnEmptyErrorList(string errorsJson)
    {
        _client.Setup(c => c.GetVehicleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Deserialize($$"""
                { "vehicle": { "vin": "TMBJB9NY0RF000003", "name": "Enyaq", "licensePlate": "EF-789-G" }{{errorsJson}} }
                """));

        var result = await ExecuteAsync(new GetVehicleStatusSettings());
        var output = (GetVehicleStatusOutput)result.OutputData!;

        Assert.Multiple(() =>
        {
            Assert.That(output.Vin, Is.EqualTo("TMBJB9NY0RF000003"));
            Assert.That(output.Errors, Is.Empty);
            Assert.That(output.VehicleImageUrl, Is.Null);
        });
    }

    [Test]
    public async Task ExecuteAsync_ChargingWithoutStatusOrBattery_LeavesBatteryAndChargingEmpty()
    {
        _client.Setup(c => c.GetVehicleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Deserialize("""
                {
                  "vehicle": {
                    "vin": "TMBJB9NY0RF000004",
                    "name": "Enyaq",
                    "charging": { "status": { "state": "READY_FOR_CHARGING" }, "carCapturedTimestamp": "2026-11-23T07:00:00Z" }
                  }
                }
                """));

        var output = (GetVehicleStatusOutput)(await ExecuteAsync(new GetVehicleStatusSettings())).OutputData!;

        Assert.Multiple(() =>
        {
            Assert.That(output.ChargingState, Is.EqualTo("READY_FOR_CHARGING"));
            Assert.That(output.StateOfChargeInPercent, Is.Null);
            Assert.That(output.RemainingCruisingRangeInMeters, Is.Null);
            Assert.That(output.CarCapturedTimestamp, Is.EqualTo(DateTimeOffset.Parse("2026-11-23T07:00:00Z")));
        });
    }

    [Test]
    public async Task ExecuteAsync_ChargingWithoutStatus_LeavesChargingEmpty()
    {
        _client.Setup(c => c.GetVehicleAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Deserialize("""
                { "vehicle": { "vin": "TMBJB9NY0RF000005", "name": "Enyaq", "charging": { "carCapturedTimestamp": "2026-11-23T07:00:00Z" } } }
                """));

        var output = (GetVehicleStatusOutput)(await ExecuteAsync(new GetVehicleStatusSettings())).OutputData!;

        Assert.Multiple(() =>
        {
            Assert.That(output.ChargingState, Is.Null);
            Assert.That(output.StateOfChargeInPercent, Is.Null);
            Assert.That(output.ChargeType, Is.Null);
        });
    }

    private static VehicleResponse Deserialize(string json)
        => JsonSerializer.Deserialize<VehicleResponse>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

    // Shape of GET api/v1/vehicles/{vin} of the MyŠkoda Public API, trimmed to what the action reads.
    private const string ChargingVehicleJson = """
        {
          "vehicle": {
            "vin": "TMBJB9NY0RF000001",
            "name": "Enyaq",
            "licensePlate": "AB-123-C",
            "renderUrl": "https://ip-modcwp.azureedge.net/enyaq/render.png",
            "odometer": { "mileageInKm": 12345, "carCapturedTimestamp": "2026-11-19T08:00:00Z" },
            "charging": {
              "isVehicleInSavedLocation": true,
              "status": {
                "chargingRateInKilometersPerHour": 48.0,
                "chargePowerInKw": 10.5,
                "remainingTimeToFullyChargedInMinutes": 95,
                "fullyChargedAt": "2026-11-19T09:50:00Z",
                "state": "CHARGING",
                "chargeType": "AC",
                "battery": { "remainingCruisingRangeInMeters": 287000, "stateOfChargeInPercent": 64 }
              },
              "settings": {
                "targetStateOfChargeInPercent": 80,
                "batteryCareModeTargetValueInPercent": 80,
                "preferredChargeMode": "MANUAL",
                "availableChargeModes": [ "MANUAL" ],
                "chargingCareMode": "ACTIVATED",
                "autoUnlockPlugWhenCharged": "OFF",
                "maxChargeCurrentAc": "MAXIMUM",
                "maxChargeCurrentAcAmpere": 16
              },
              "carCapturedTimestamp": "2026-11-19T08:15:00Z"
            }
          },
          "errors": []
        }
        """;

    private const string ParkedVehicleWithoutChargingJson = """
        {
          "vehicle": {
            "vin": "TMBJB9NY0RF000002",
            "name": "Elroq",
            "licensePlate": "CD-456-E",
            "renderUrl": "https://ip-modcwp.azureedge.net/elroq/render.png",
            "odometer": { "mileageInKm": 5400, "carCapturedTimestamp": "2026-11-18T17:40:00Z" }
          },
          "errors": [ { "type": "MISSING_CHARGING_DATA", "description": "Charging data is unavailable." } ]
        }
        """;

    private Task<ActionResult> ExecuteAsync(GetVehicleStatusSettings settings) => _action.ExecuteAsync(
        new ActionContext
        {
            AutomationId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            StepId = Guid.NewGuid(),
            ActionAlias = "community.automate.skoda.getVehicleStatus",
            Settings = settings,
            // What the engine auto-resolves when the step has no connection selected.
            Connection = CreateConfiguredConnection(_stepVehicle, new SkodaConnectionSettings { ApiKey = "step-key", Vin = "STEPVIN" }),
            ExecutionContext = CreateExecutionContext(_stepVehicle.Id, _boundVehicle.Id),
        },
        CancellationToken.None);

    private static VehicleResponse CreateVehicleResponse(string vin) => new(
        new Vehicle(vin, "Enyaq", "AB-123-C", new Uri("https://example.com/render.png"),
            Status: null, FuelStatus: null, Odometer: null, ParkingPosition: null, AirConditioning: null,
            AuxiliaryHeating: null, ActiveVentilation: null, Charging: null, ChargingProfiles: null),
        Errors: []);
}
