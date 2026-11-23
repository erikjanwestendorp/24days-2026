using System.Text.Json;
using Fleet.Data.ContentTypes;
using Fleet.Web.Website.FleetDashboard;
using Microsoft.Extensions.Options;
using Moq;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace Fleet.Tests.Website;

public class FleetDashboardBuilderTests
{
    private FleetDashboardBuilder _builder = null!;

    [SetUp]
    public void SetUp() => _builder = CreateBuilder(new FleetDashboardOptions());

    [Test]
    public void Build_MapsAllValuesOfAVehicle()
    {
        var vehicle = CreateVehicle("Enyaq", new()
        {
            ["licensePlate"] = "AB-123-C",
            ["brand"] = "Škoda",
            ["vehicleImageUrl"] = "https://example.com/render.png",
            ["mileageInKm"] = 12345,
            ["stateOfChargeInPercent"] = 66,
            ["remainingRangeInKm"] = 268,
            ["chargingState"] = "CHARGING",
            ["chargeType"] = "AC",
            ["chargePowerInKw"] = 7.2m,
            ["remainingTimeToFullyChargedInMinutes"] = 95,
            ["latitude"] = 52.090737m,
            ["longitude"] = 5.12142m,
            ["formattedAddress"] = "Domplein 1, Utrecht",
            ["carCapturedTimestamp"] = new DateTime(2026, 11, 22, 17, 33, 22, DateTimeKind.Unspecified),
            ["lastUpdated"] = new DateTime(2026, 11, 22, 17, 38, 1, DateTimeKind.Unspecified),
        });

        var card = _builder.Build([vehicle]).Vehicles.Single();

        Assert.Multiple(() =>
        {
            Assert.That(card.Key, Is.EqualTo(vehicle.Key));
            Assert.That(card.Name, Is.EqualTo("Enyaq"));
            Assert.That(card.LicensePlate, Is.EqualTo("AB-123-C"));
            Assert.That(card.Brand, Is.EqualTo("Škoda"));
            Assert.That(card.ExternalImageUrl, Is.EqualTo("https://example.com/render.png"));
            Assert.That(card.Image, Is.Null);
            Assert.That(card.MileageInKm, Is.EqualTo(12345));
            Assert.That(card.StateOfChargeInPercent, Is.EqualTo(66));
            Assert.That(card.BatteryLevel, Is.EqualTo(BatteryLevel.High));
            Assert.That(card.RemainingRangeInKm, Is.EqualTo(268));
            Assert.That(card.ChargingState, Is.EqualTo("CHARGING"));
            Assert.That(card.ChargingStateLabel, Is.EqualTo("Charging"));
            Assert.That(card.IsCharging, Is.True);
            Assert.That(card.ChargeType, Is.EqualTo("AC"));
            Assert.That(card.ChargePowerInKw, Is.EqualTo(7.2m));
            Assert.That(card.RemainingTimeToFullyChargedInMinutes, Is.EqualTo(95));
            Assert.That(card.Latitude, Is.EqualTo(52.090737m));
            Assert.That(card.Longitude, Is.EqualTo(5.12142m));
            Assert.That(card.HasLocation, Is.True);
            Assert.That(card.FormattedAddress, Is.EqualTo("Domplein 1, Utrecht"));
            // Stored in UTC; shown in Europe/Amsterdam (UTC+1 in November).
            Assert.That(card.ReportedAt, Is.EqualTo(new DateTimeOffset(2026, 11, 22, 18, 33, 22, TimeSpan.FromHours(1))));
            Assert.That(card.ReportedAt!.Value.Offset, Is.EqualTo(TimeSpan.FromHours(1)));
        });
    }

    [Test]
    public void Build_LeavesUnknownValuesNull_InsteadOfZero()
    {
        var card = _builder.Build([CreateVehicle("Enyaq", new() { ["licensePlate"] = "  " })]).Vehicles.Single();

        Assert.Multiple(() =>
        {
            Assert.That(card.LicensePlate, Is.Null);
            Assert.That(card.StateOfChargeInPercent, Is.Null);
            Assert.That(card.BatteryLevel, Is.EqualTo(BatteryLevel.Unknown));
            Assert.That(card.RemainingRangeInKm, Is.Null);
            Assert.That(card.ChargePowerInKw, Is.Null);
            Assert.That(card.ChargingStateLabel, Is.Null);
            Assert.That(card.IsCharging, Is.False);
            Assert.That(card.HasLocation, Is.False);
            Assert.That(card.ReportedAt, Is.Null);
        });
    }

    [Test]
    public void Build_UsesLastUpdated_WhenTheCarDidNotReportATime()
    {
        var card = _builder.Build([CreateVehicle("Enyaq", new()
        {
            ["lastUpdated"] = new DateTime(2026, 7, 1, 10, 0, 0),
        })]).Vehicles.Single();

        // UTC+2 in summer.
        Assert.That(card.ReportedAt, Is.EqualTo(new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.FromHours(2))));
    }

    [TestCase(0, BatteryLevel.Low)]
    [TestCase(19, BatteryLevel.Low)]
    [TestCase(20, BatteryLevel.Medium)]
    [TestCase(49, BatteryLevel.Medium)]
    [TestCase(50, BatteryLevel.High)]
    [TestCase(100, BatteryLevel.High)]
    public void Build_DerivesTheBatteryLevelFromTheThresholds(int stateOfCharge, BatteryLevel expected)
    {
        var card = _builder.Build([CreateVehicle("Enyaq", new() { ["stateOfChargeInPercent"] = stateOfCharge })]).Vehicles.Single();

        Assert.That(card.BatteryLevel, Is.EqualTo(expected));
    }

    [Test]
    public void Build_CalculatesTheSummaryOverKnownValuesOnly()
    {
        var model = _builder.Build(
        [
            CreateVehicle("Enyaq", new()
            {
                ["stateOfChargeInPercent"] = 66, ["remainingRangeInKm"] = 268, ["chargingState"] = "charging",
                ["carCapturedTimestamp"] = new DateTime(2026, 11, 22, 17, 33, 0),
            }),
            CreateVehicle("Elroq", new()
            {
                ["stateOfChargeInPercent"] = 15, ["remainingRangeInKm"] = 52, ["chargingState"] = "READY_FOR_CHARGING",
                ["carCapturedTimestamp"] = new DateTime(2026, 11, 22, 18, 5, 0),
            }),
            CreateVehicle("Unknown", []),
        ]);

        Assert.Multiple(() =>
        {
            Assert.That(model.Summary.VehicleCount, Is.EqualTo(3));
            Assert.That(model.Summary.ChargingCount, Is.EqualTo(1));
            Assert.That(model.Summary.LowBatteryCount, Is.EqualTo(1), "Elroq at 15 %");
            Assert.That(model.Summary.AverageStateOfChargeInPercent, Is.EqualTo(41), "(66 + 15) / 2 = 40.5, rounded away from zero");
            Assert.That(model.Summary.TotalRemainingRangeInKm, Is.EqualTo(320));
            Assert.That(model.Summary.LastReportedAt, Is.EqualTo(new DateTimeOffset(2026, 11, 22, 18, 5, 0, TimeSpan.Zero)));
            Assert.That(model.Vehicles.Single(v => v.Name == "Elroq").ChargingStateLabel, Is.EqualTo("Ready for charging"));
        });
    }

    [Test]
    public void Build_WithoutVehicles_ReturnsAnEmptySummary()
    {
        var model = _builder.Build([]);

        Assert.Multiple(() =>
        {
            Assert.That(model.Vehicles, Is.Empty);
            Assert.That(model.Summary.VehicleCount, Is.Zero);
            Assert.That(model.Summary.AverageStateOfChargeInPercent, Is.Null);
            Assert.That(model.Summary.TotalRemainingRangeInKm, Is.Zero);
            Assert.That(model.Summary.LastReportedAt, Is.Null);
        });
    }

    [Test]
    public void Build_OrdersVehiclesByName()
    {
        var model = _builder.Build([CreateVehicle("octavia", []), CreateVehicle("Enyaq", []), CreateVehicle("Elroq", [])]);

        Assert.That(model.Vehicles.Select(v => v.Name), Is.EqualTo(new[] { "Elroq", "Enyaq", "octavia" }));
    }

    [Test]
    public void Build_WithAnUnknownTimeZone_FallsBackToUtc()
    {
        var builder = CreateBuilder(new FleetDashboardOptions { TimeZone = "Not/AZone" });

        var card = builder.Build([CreateVehicle("Enyaq", new()
        {
            ["carCapturedTimestamp"] = new DateTime(2026, 11, 22, 17, 33, 22),
        })]).Vehicles.Single();

        Assert.That(card.ReportedAt!.Value.Offset, Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void Build_FormatsTheDisplayTextOnce_ForTheCardAndTheLiveRefresh()
    {
        var model = _builder.Build([CreateVehicle("Enyaq", new()
        {
            ["stateOfChargeInPercent"] = 66,
            ["remainingRangeInKm"] = 1268,
            ["chargingState"] = "CHARGING",
            ["chargeType"] = "AC",
            ["chargePowerInKw"] = 7.25m,
            ["remainingTimeToFullyChargedInMinutes"] = 95,
            ["mileageInKm"] = 12345,
            ["latitude"] = 52.09m,
            ["longitude"] = 5.12m,
            ["carCapturedTimestamp"] = new DateTime(2026, 11, 22, 8, 30, 0),
        })]);

        Assert.Multiple(() =>
        {
            var text = model.Vehicles.Single().Text;
            Assert.That(text.StateOfCharge, Is.EqualTo("66 %"));
            Assert.That(text.Range, Is.EqualTo("1,268 km"), "en-US by default, whatever the server culture");
            Assert.That(text.Status, Is.EqualTo("Charging"));
            Assert.That(text.ChargingDetails, Is.EqualTo("7.3 kW, AC, full in 1 h 35 min"));
            Assert.That(text.Location, Is.EqualTo("Address unknown"), "coordinates without an address");
            Assert.That(text.Mileage, Is.EqualTo("12,345 km"));
            Assert.That(text.ReportedAt, Is.EqualTo("22 Nov, 09:30"));
            Assert.That(model.Summary.LastReportedAtText, Is.EqualTo("22 Nov, 09:30"));
        });
    }

    [Test]
    public void Build_UsesPlaceholderTexts_ForUnknownValues()
    {
        var text = _builder.Build([CreateVehicle("Enyaq", new() { ["chargingState"] = "READY_FOR_CHARGING", ["chargePowerInKw"] = 0m })])
            .Vehicles.Single().Text;

        Assert.That(text, Is.EqualTo(new VehicleCardText(
            "Battery level unknown", "Unknown", "Ready for charging", null, "Unknown", null, null)), "no charging details when not charging");
    }

    [TestCase("READY_FOR_CHARGING", "Ready for charging")]
    [TestCase("CONNECT_CABLE", "Connect cable")]
    [TestCase("Charging", "Charging")]
    [TestCase(" ", null)]
    [TestCase(null, null)]
    public void ToLabel_MakesStateCodesReadable(string? state, string? expected)
        => Assert.That(FleetDashboardBuilder.ToLabel(state), Is.EqualTo(expected));

    [Test]
    public void Json_ContainsWhatTheFrontEndNeeds_WithoutVinAndSafeForAScriptElement()
    {
        var model = _builder.Build([CreateVehicle("</script><b>Enyaq</b>", new()
        {
            ["vin"] = "TMBJB9NY0RF000001",
            ["stateOfChargeInPercent"] = 66,
            ["latitude"] = 52.090737m,
            ["longitude"] = 5.12142m,
        })]);

        var json = FleetDashboardJson.Serialize(model);
        var vehicle = JsonDocument.Parse(json).RootElement.GetProperty("vehicles")[0];

        Assert.Multiple(() =>
        {
            Assert.That(json, Does.Not.Contain("TMBJB9NY0RF000001"));
            Assert.That(json, Does.Not.Contain("<"), "angle brackets are escaped");
            Assert.That(vehicle.GetProperty("name").GetString(), Is.EqualTo("</script><b>Enyaq</b>"));
            Assert.That(vehicle.GetProperty("stateOfChargeInPercent").GetInt32(), Is.EqualTo(66));
            Assert.That(vehicle.GetProperty("batteryLevel").GetString(), Is.EqualTo("high"));
            Assert.That(vehicle.GetProperty("latitude").GetDecimal(), Is.EqualTo(52.090737m));
            Assert.That(vehicle.TryGetProperty("remainingRangeInKm", out _), Is.False, "unknown values are left out");
            Assert.That(JsonDocument.Parse(json).RootElement.GetProperty("summary").GetProperty("vehicleCount").GetInt32(), Is.EqualTo(1));
            Assert.That(JsonDocument.Parse(json).RootElement.GetProperty("summary").GetProperty("lowBatteryCount").GetInt32(), Is.Zero);
        });
    }

    private static FleetDashboardBuilder CreateBuilder(FleetDashboardOptions options) => new(Options.Create(options));

    /// <summary>
    /// A Vehicle model over a mocked published node: <paramref name="values"/> holds the properties that have a value.
    /// </summary>
    private static Vehicle CreateVehicle(string name, Dictionary<string, object> values)
    {
        var content = new Mock<IPublishedContent>();
        content.SetupGet(c => c.Name).Returns(name);
        content.SetupGet(c => c.Key).Returns(Guid.NewGuid());
        content.Setup(c => c.GetProperty(It.IsAny<string>())).Returns((string alias) =>
        {
            var property = new Mock<IPublishedProperty>();
            property.SetupGet(p => p.Alias).Returns(alias);
            property.Setup(p => p.HasValue(It.IsAny<string?>(), It.IsAny<string?>())).Returns(values.ContainsKey(alias));
            property.Setup(p => p.GetValue(It.IsAny<string?>(), It.IsAny<string?>())).Returns(values.GetValueOrDefault(alias));
            return property.Object;
        });

        return new Vehicle(content.Object, Mock.Of<IPublishedValueFallback>());
    }
}
