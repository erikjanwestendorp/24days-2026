using Fleet.Automations.Connections;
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
