using Fleet.Automations.Actions;
using Json.Schema;
using Moq;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Connections;
using Umbraco.Automate.Core.Execution;
using Umbraco.Automate.Core.Settings;
using static Fleet.Tests.Automations.AutomateTestData;

namespace Fleet.Tests.Automations;

/// <summary>
/// Ported from GetConnectionsActionTests in https://github.com/umbraco/Umbraco.Automate/pull/600
/// (xUnit/Shouldly there, NUnit here), with the alias adjusted to this project.
/// </summary>
public class GetConnectionsActionTests
{
    private Mock<IConnectionService> _connectionService = null!;
    private GetConnectionsAction _action = null!;

    private readonly Connection _skodaB = CreateConnection("Skoda - Vehicle B", "skoda");
    private readonly Connection _skodaA = CreateConnection("Skoda - Vehicle A", "skoda");
    private readonly Connection _github = CreateConnection("GitHub", "github");
    private readonly Connection _otherWorkspaceSkoda = CreateConnection("Skoda - Other workspace", "skoda");

    [SetUp]
    public void SetUp()
    {
        _connectionService = new Mock<IConnectionService>();
        _connectionService.Setup(s => s.GetAllConnectionsAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync([_skodaB, _github, _otherWorkspaceSkoda, _skodaA]);

        _action = new GetConnectionsAction(
            new ActionInfrastructure(Mock.Of<IEditableModelResolver>()),
            _connectionService.Object);
    }

    [Test]
    public void HasCorrectAlias()
        => Assert.That(_action.Alias, Is.EqualTo("community.automate.getConnections"));

    [Test]
    public void HasCorrectName()
        => Assert.That(_action.Name, Is.EqualTo("Get Connections"));

    [Test]
    public void HasSettingsType()
        => Assert.That(_action.SettingsType, Is.EqualTo(typeof(GetConnectionsSettings)));

    [Test]
    public void HasNoConnectionTypeOfItsOwn()
        // It lists connections; it doesn't run against one, so it must not trigger connection auto-resolve.
        => Assert.That(_action.ConnectionTypeAlias, Is.Null);

    // Literal on purpose: these keys are what saved automations store.
    [Test]
    public void GetOutcomes_KeysAreSuccessThenNotFound_WithSuccessAsDefault()
    {
        var outcomes = _action.GetOutcomes();

        Assert.That(outcomes.Select(o => o.Key), Is.EqualTo(new[] { "success", "notFound" }));
        Assert.That(outcomes.Single(o => o.IsDefault).Key, Is.EqualTo("success"));
    }

    [Test]
    public void OutputSchema_ExposesOnlyNonSensitiveConnectionMetadata()
    {
        var schema = _action.GetOutputSchema();
        Assert.That(schema, Is.Not.Null);
        var properties = schema!.GetKeyword<PropertiesKeyword>()?.Properties;
        Assert.That(properties, Is.Not.Null);
        Assert.That(properties!.Keys, Is.EquivalentTo(new[] { "connections", "count", "first" }));

        Assert.That(
            typeof(GetConnectionsItem).GetProperties().Select(p => p.Name),
            Is.EquivalentTo(new[] { "Id", "Name", "Alias", "TypeAlias" }));
    }

    [Test]
    public async Task ExecuteAsync_NoTypeFilter_ReturnsAllAllowedConnectionsOrderedByName()
    {
        var output = await ExecuteAsync(new GetConnectionsSettings(), _skodaA.Id, _skodaB.Id, _github.Id);

        Assert.That(output.Connections.Select(c => c.Name), Is.EqualTo(new[] { "GitHub", "Skoda - Vehicle A", "Skoda - Vehicle B" }));
        Assert.That(output.Count, Is.EqualTo(3));
        Assert.That(output.First!.Name, Is.EqualTo("GitHub"));
    }

    [Test]
    public async Task ExecuteAsync_TypeFilter_ReturnsOnlyConnectionsOfThatType()
    {
        var output = await ExecuteAsync(
            new GetConnectionsSettings { ConnectionType = "skoda" }, _skodaA.Id, _skodaB.Id, _github.Id);

        Assert.That(output.Connections.Select(c => c.Id), Is.EqualTo(new[] { _skodaA.Id, _skodaB.Id }));
    }

    [Test]
    public async Task ExecuteAsync_TypeFilter_IsCaseInsensitiveAndTrimmed()
    {
        var output = await ExecuteAsync(
            new GetConnectionsSettings { ConnectionType = " SKODA " }, _skodaA.Id, _github.Id);

        Assert.That(output.Connections.Single().Id, Is.EqualTo(_skodaA.Id));
    }

    [Test]
    public async Task ExecuteAsync_NeverReturnsConnectionsOutsideTheWorkspace()
    {
        var output = await ExecuteAsync(new GetConnectionsSettings { ConnectionType = "skoda" }, _skodaA.Id);

        Assert.That(output.Connections.Select(c => c.Id), Does.Not.Contain(_otherWorkspaceSkoda.Id));
        Assert.That(output.Connections.Single().Id, Is.EqualTo(_skodaA.Id));
    }

    [Test]
    public async Task ExecuteAsync_MapsConnectionMetadata()
    {
        var output = await ExecuteAsync(new GetConnectionsSettings(), _github.Id);

        var item = output.Connections.Single();
        Assert.Multiple(() =>
        {
            Assert.That(item.Id, Is.EqualTo(_github.Id));
            Assert.That(item.Name, Is.EqualTo("GitHub"));
            Assert.That(item.Alias, Is.EqualTo(_github.Alias));
            Assert.That(item.TypeAlias, Is.EqualTo("github"));
        });
    }

    [Test]
    public async Task ExecuteAsync_Matches_UsesTheDefaultOutcome()
    {
        var result = await ExecuteRawAsync(new GetConnectionsSettings(), _github.Id);

        Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Success));
        Assert.That(result.Outcome, Is.Null);
    }

    [Test]
    public async Task ExecuteAsync_NoMatches_ReturnsNotFoundWithAnEmptyList()
    {
        var result = await ExecuteRawAsync(new GetConnectionsSettings { ConnectionType = "slack" }, _skodaA.Id, _github.Id);

        Assert.That(result.Status, Is.EqualTo(ActionResultStatus.Success));
        Assert.That(result.Outcome, Is.EqualTo(GetConnectionsAction.OutcomeNotFound));
        var output = result.OutputData as GetConnectionsOutput;
        Assert.That(output, Is.Not.Null);
        Assert.That(output!.Connections, Is.Empty);
        Assert.That(output.First, Is.Null);
    }

    [Test]
    public async Task ExecuteAsync_WorkspaceWithoutConnections_ReturnsNotFoundWithoutQueryingConnections()
    {
        var result = await ExecuteRawAsync(new GetConnectionsSettings());

        Assert.That(result.Outcome, Is.EqualTo(GetConnectionsAction.OutcomeNotFound));
        _connectionService.Verify(s => s.GetAllConnectionsAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public async Task ExecuteAsync_WithoutAnExecutionContext_ReturnsNotFound()
    {
        var context = CreateContext(new GetConnectionsSettings(), executionContext: null);

        var result = await _action.ExecuteAsync(context, CancellationToken.None);

        Assert.That(result.Outcome, Is.EqualTo(GetConnectionsAction.OutcomeNotFound));
    }

    private async Task<GetConnectionsOutput> ExecuteAsync(GetConnectionsSettings settings, params Guid[] allowedConnections)
    {
        var result = await ExecuteRawAsync(settings, allowedConnections);
        Assert.That(result.OutputData, Is.InstanceOf<GetConnectionsOutput>());
        return (GetConnectionsOutput)result.OutputData!;
    }

    private Task<ActionResult> ExecuteRawAsync(GetConnectionsSettings settings, params Guid[] allowedConnections)
        => _action.ExecuteAsync(CreateContext(settings, CreateExecutionContext(allowedConnections)), CancellationToken.None);

    private static ActionContext CreateContext(GetConnectionsSettings settings, AutomationExecutionContext? executionContext) => new()
    {
        AutomationId = Guid.NewGuid(),
        RunId = Guid.NewGuid(),
        StepId = Guid.NewGuid(),
        ActionAlias = "community.automate.getConnections",
        Settings = settings,
        ExecutionContext = executionContext,
    };
}
