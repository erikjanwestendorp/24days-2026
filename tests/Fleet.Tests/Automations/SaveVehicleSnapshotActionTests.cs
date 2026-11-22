using Fleet.Automations.Vehicles;
using Moq;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Security;
using Umbraco.Automate.Core.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentPublishing;
using Umbraco.Cms.Core.Persistence.Querying;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Web;
using static Fleet.Tests.Automations.AutomateTestData;

namespace Fleet.Tests.Automations;

public class SaveVehicleSnapshotActionTests
{
    private const int FleetId = 1100;
    private const int UserId = -1;
    private const string Vin = "TMBJB9NY0RF000001";

    private static readonly DateTimeOffset Now = new(2026, 11, 22, 10, 15, 30, 123, TimeSpan.Zero);

    private Mock<IContentService> _contentService = null!;
    private Mock<IContentPublishingService> _publishingService = null!;
    private Mock<IAutomationActionAuthorizer> _authorizer = null!;
    private SaveVehicleSnapshotAction _action = null!;

    private readonly Guid _fleetKey = Guid.NewGuid();
    private List<IContent> _children = null!;
    private FakeContent? _createdVehicle;

    [SetUp]
    public void SetUp()
    {
        _children = [];
        _createdVehicle = null;

        _contentService = new Mock<IContentService>();
        _contentService.Setup(s => s.GetById(_fleetKey))
            .Returns(Mock.Of<IContent>(c => c.Id == FleetId && c.Key == _fleetKey && c.Name == "Fleet"));

        long total = 0;
        _contentService
            .Setup(s => s.GetPagedChildren(FleetId, It.IsAny<long>(), It.IsAny<int>(), out total,
                null, It.IsAny<IQuery<IContent>?>(), It.IsAny<Ordering?>(), It.IsAny<bool>()))
            .Returns(() => _children);

        _contentService.Setup(s => s.Create(It.IsAny<string>(), _fleetKey, "vehicle", UserId))
            .Returns((string name, Guid _, string _, int _) => (_createdVehicle = new FakeContent(name, published: false)).Object);

        _contentService.Setup(s => s.Save(It.IsAny<IContent>(), It.IsAny<int?>(), It.IsAny<ContentScheduleCollection?>()))
            .Returns(OperationResult.Succeed(new EventMessages()));

        _publishingService = new Mock<IContentPublishingService>();
        _publishingService
            .Setup(s => s.PublishAsync(It.IsAny<Guid>(), It.IsAny<ICollection<CulturePublishScheduleModel>>(), It.IsAny<Guid>()))
            .ReturnsAsync(Attempt.SucceedWithStatus(ContentPublishingOperationStatus.Success, new ContentPublishingResult()));

        _authorizer = new Mock<IAutomationActionAuthorizer>();
        _authorizer
            .Setup(a => a.AuthorizeContentAsync(_fleetKey, It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AutomationAuthorizationResult.Success);

        var userIdKeyResolver = new Mock<IUserIdKeyResolver>();
        userIdKeyResolver.Setup(r => r.GetAsync(It.IsAny<Guid>())).ReturnsAsync(UserId);

        var umbracoContextFactory = new Mock<IUmbracoContextFactory>();
        umbracoContextFactory.Setup(f => f.EnsureUmbracoContext())
            .Returns(new UmbracoContextReference(Mock.Of<IUmbracoContext>(), false, Mock.Of<IUmbracoContextAccessor>()));

        _action = new SaveVehicleSnapshotAction(
            new ActionInfrastructure(Mock.Of<IEditableModelResolver>()),
            _contentService.Object,
            _publishingService.Object,
            userIdKeyResolver.Object,
            umbracoContextFactory.Object,
            _authorizer.Object,
            new FixedTimeProvider(Now));
    }

    [Test]
    public async Task NewVin_CreatesAVehicleNamedAfterTheCar_WithTheSnapshotValues()
    {
        var result = await ExecuteAsync(Snapshot());

        Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Success));
        Assert.That(result.Outcome, Is.EqualTo(SaveVehicleSnapshotAction.OutcomeCreated));
        _contentService.Verify(s => s.Create("Enyaq", _fleetKey, "vehicle", UserId), Times.Once);

        var values = _createdVehicle!.Values;
        Assert.Multiple(() =>
        {
            Assert.That(values["vin"], Is.EqualTo(Vin));
            Assert.That(values["licensePlate"], Is.EqualTo("AB-123-C"));
            Assert.That(values["brand"], Is.EqualTo("Škoda"));
            Assert.That(values["connectionTypeAlias"], Is.EqualTo("community.skoda"));
            Assert.That(values["mileageInKm"], Is.EqualTo(12345));
            Assert.That(values["stateOfChargeInPercent"], Is.EqualTo(64));
            Assert.That(values["remainingRangeInKm"], Is.EqualTo(288), "287 600 m rounds to 288 km");
            Assert.That(values["chargingState"], Is.EqualTo("CHARGING"));
            Assert.That(values["chargePowerInKw"], Is.EqualTo(10.5m));
            Assert.That(values["remainingTimeToFullyChargedInMinutes"], Is.EqualTo(95));
            Assert.That(values["latitude"], Is.EqualTo(52.090737m), "rounded to the 6 decimals Umbraco stores");
            Assert.That(values["longitude"], Is.EqualTo(5.12142m));
            Assert.That(values["vehicleImageUrl"], Is.EqualTo("https://ip-modcwp.azureedge.net/enyaq/render.png"));
            Assert.That(values["carCapturedTimestamp"], Is.EqualTo(new DateTime(2026, 11, 22, 10, 0, 5, DateTimeKind.Utc)));
            Assert.That(values["lastUpdated"], Is.EqualTo(new DateTime(2026, 11, 22, 10, 15, 30, DateTimeKind.Utc)));
            Assert.That(values, Does.Not.ContainKey("image"), "the editor's image is never written");
        });

        _contentService.Verify(s => s.Save(_createdVehicle.Object, UserId, null), Times.Once);
        _publishingService.Verify(s => s.PublishAsync(_createdVehicle.Object.Key, It.IsAny<ICollection<CulturePublishScheduleModel>>(), It.IsAny<Guid>()), Times.Once);

        var output = (SaveVehicleSnapshotOutput)result.OutputData!;
        Assert.That(output.Created && output.Saved && output.Published, Is.True);
    }

    [TestCase("", "AB-123-C", "AB-123-C")]
    [TestCase("  ", "", Vin)]
    public async Task NewVinWithoutName_FallsBackToTheLicensePlateThenTheVin(string name, string licensePlate, string expectedName)
    {
        var settings = Snapshot();
        settings.Name = name;
        settings.LicensePlate = licensePlate;

        await ExecuteAsync(settings);

        _contentService.Verify(s => s.Create(expectedName, _fleetKey, "vehicle", UserId), Times.Once);
    }

    [Test]
    public async Task KnownVin_UpdatesTheExistingVehicle_AndKeepsItsName()
    {
        var existing = new FakeContent("Company car Erik", published: true);
        existing.Values["vin"] = Vin.ToLowerInvariant();
        existing.Values["stateOfChargeInPercent"] = 80;
        existing.Values["image"] = "editor-image";
        _children.Add(existing.Object);

        var result = await ExecuteAsync(Snapshot());

        Assert.That(result.Outcome, Is.EqualTo(SaveVehicleSnapshotAction.OutcomeUpdated));
        _contentService.Verify(s => s.Create(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<int>()), Times.Never);
        existing.VerifyNameNeverSet();
        Assert.That(existing.Values["stateOfChargeInPercent"], Is.EqualTo(64));
        Assert.That(existing.Values["image"], Is.EqualTo("editor-image"));
        _contentService.Verify(s => s.Save(existing.Object, UserId, null), Times.Once);
    }

    [Test]
    public async Task UnchangedSnapshot_SavesNothing()
    {
        // The node as the first run left it, with values read back from the database: a
        // coordinate with trailing zeros and a date without a kind.
        await ExecuteAsync(Snapshot());
        var stored = _createdVehicle!;
        stored.MarkPublished();
        stored.Values["latitude"] = 52.090737000m;
        stored.Values["carCapturedTimestamp"] = new DateTime(2026, 11, 22, 10, 0, 5, DateTimeKind.Unspecified);
        _children.Add(stored.Object);
        _contentService.Invocations.Clear();
        _publishingService.Invocations.Clear();

        var result = await ExecuteAsync(Snapshot());

        Assert.That(result.Outcome, Is.EqualTo(SaveVehicleSnapshotAction.OutcomeUnchanged));
        Assert.That(((SaveVehicleSnapshotOutput)result.OutputData!).Saved, Is.False);
        _contentService.Verify(s => s.Save(It.IsAny<IContent>(), It.IsAny<int?>(), It.IsAny<ContentScheduleCollection?>()), Times.Never);
        _publishingService.VerifyNoOtherCalls();
    }

    [Test]
    public async Task UnchangedSnapshotOfAnUnpublishedVehicle_IsPublishedAnyway()
    {
        await ExecuteAsync(Snapshot());
        _children.Add(_createdVehicle!.Object);
        _publishingService.Invocations.Clear();

        var result = await ExecuteAsync(Snapshot());

        Assert.That(result.Outcome, Is.EqualTo(SaveVehicleSnapshotAction.OutcomeUpdated));
        _publishingService.Verify(s => s.PublishAsync(It.IsAny<Guid>(), It.IsAny<ICollection<CulturePublishScheduleModel>>(), It.IsAny<Guid>()), Times.Once);
    }

    [Test]
    public async Task EmptyOrInvalidValues_ClearTheProperty()
    {
        var existing = new FakeContent("Enyaq", published: true);
        existing.Values["vin"] = Vin;
        existing.Values["chargePowerInKw"] = 10.5m;
        existing.Values["latitude"] = 52.1m;
        _children.Add(existing.Object);

        var settings = Snapshot();
        settings.ChargePowerInKw = "";
        settings.Latitude = "not a number";

        await ExecuteAsync(settings);

        Assert.That(existing.Values["chargePowerInKw"], Is.Null);
        Assert.That(existing.Values["latitude"], Is.Null);
    }

    [Test]
    public async Task PublishOff_SavesWithoutPublishing()
    {
        var settings = Snapshot();
        settings.Publish = false;

        var result = await ExecuteAsync(settings);

        Assert.That(((SaveVehicleSnapshotOutput)result.OutputData!).Published, Is.False);
        _contentService.Verify(s => s.Save(It.IsAny<IContent>(), UserId, null), Times.Once);
        _publishingService.VerifyNoOtherCalls();
    }

    [TestCase(null, Vin)]
    [TestCase("not-a-key", Vin)]
    [TestCase("FLEET", "")]
    public async Task MissingFleetNodeOrVin_FailsAsValidationError(string? fleetNode, string vin)
    {
        var settings = Snapshot();
        settings.FleetNode = fleetNode == "FLEET" ? _fleetKey.ToString() : fleetNode;
        settings.Vin = vin;

        var result = await ExecuteAsync(settings);

        Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Failed));
        Assert.That(result.ErrorCategory, Is.EqualTo(StepRunErrorCategory.Validation));
        _contentService.Verify(s => s.Save(It.IsAny<IContent>(), It.IsAny<int?>(), It.IsAny<ContentScheduleCollection?>()), Times.Never);
    }

    [Test]
    public async Task ServiceAccountWithoutPermissionOnTheFleetNode_FailsWithoutTouchingContent()
    {
        _authorizer
            .Setup(a => a.AuthorizeContentAsync(_fleetKey, It.IsAny<IReadOnlySet<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(AutomationAuthorizationResult.Fail("No access"));

        var result = await ExecuteAsync(Snapshot());

        Assert.That(result.ErrorCategory, Is.EqualTo(StepRunErrorCategory.Authentication));
        _contentService.Verify(s => s.GetById(It.IsAny<Guid>()), Times.Never);
        _contentService.Verify(s => s.Create(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }

    [Test]
    public void Authorization_AsksForCreateUpdateAndPublishPermissions()
        => Assert.That(_action.RequiredPermissions, Is.EquivalentTo(new[]
        {
            Umbraco.Cms.Core.Actions.ActionNew.ActionLetter,
            Umbraco.Cms.Core.Actions.ActionUpdate.ActionLetter,
            Umbraco.Cms.Core.Actions.ActionPublish.ActionLetter,
        }));

    /// <summary>The values of a charging Enyaq, as bindings on Get Vehicle Status resolve them.</summary>
    private SaveVehicleSnapshotSettings Snapshot() => new()
    {
        FleetNode = _fleetKey.ToString(),
        Vin = Vin,
        Name = "Enyaq",
        LicensePlate = "AB-123-C",
        Brand = "Škoda",
        ConnectionTypeAlias = "community.skoda",
        MileageInKm = "12345",
        VehicleImageUrl = "https://ip-modcwp.azureedge.net/enyaq/render.png",
        CarCapturedTimestamp = "2026-11-22T10:00:05.4560000+00:00",
        StateOfChargeInPercent = "64",
        RemainingRangeInMeters = "287600",
        ChargingState = "CHARGING",
        ChargeType = "AC",
        ChargePowerInKw = "10.5",
        RemainingTimeToFullyChargedInMinutes = "95",
        Latitude = "52.0907374",
        Longitude = "5.1214201",
        FormattedAddress = "Domplein 1, Utrecht",
    };

    private Task<ActionResult> ExecuteAsync(SaveVehicleSnapshotSettings settings) => _action.ExecuteAsync(
        new ActionContext
        {
            AutomationId = Guid.NewGuid(),
            RunId = Guid.NewGuid(),
            StepId = Guid.NewGuid(),
            ActionAlias = SaveVehicleSnapshotAction.ActionAlias,
            Settings = settings,
            ExecutionContext = CreateExecutionContext(),
        },
        CancellationToken.None);

    /// <summary>A Vehicle node whose property values live in a dictionary.</summary>
    private sealed class FakeContent
    {
        private readonly Mock<IContent> _mock = new();
        private bool _published;

        public FakeContent(string name, bool published)
        {
            _published = published;
            var key = Guid.NewGuid();
            _mock.SetupGet(c => c.Key).Returns(key);
            _mock.SetupGet(c => c.Name).Returns(name);
            _mock.SetupGet(c => c.Published).Returns(() => _published);
            _mock.SetupGet(c => c.ContentType).Returns(Mock.Of<ISimpleContentType>(t => t.Alias == "vehicle"));
            _mock.Setup(c => c.HasProperty(It.IsAny<string>())).Returns(true);
            _mock.Setup(c => c.GetValue(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>()))
                .Returns((string alias, string? _, string? _, bool _) => Values.GetValueOrDefault(alias));
            _mock.Setup(c => c.GetValue<string>(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<bool>()))
                .Returns((string alias, string? _, string? _, bool _) => Values.GetValueOrDefault(alias) as string);
            _mock.Setup(c => c.SetValue(It.IsAny<string>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<string?>()))
                .Callback((string alias, object? value, string? _, string? _) => Values[alias] = value);
        }

        public Dictionary<string, object?> Values { get; } = [];

        public IContent Object => _mock.Object;

        public void MarkPublished() => _published = true;

        public void VerifyNameNeverSet() => _mock.VerifySet(c => c.Name = It.IsAny<string>(), Times.Never);
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
