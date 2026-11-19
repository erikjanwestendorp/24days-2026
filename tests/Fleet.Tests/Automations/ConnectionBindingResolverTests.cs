using Fleet.Automations.Connections;
using Moq;
using Umbraco.Automate.Core.Connections;
using static Fleet.Tests.Automations.AutomateTestData;

namespace Fleet.Tests.Automations;

/// <summary>
/// Covers the same run-time checks as the bound-connection cases of StepConnectionResolverTests in
/// https://github.com/umbraco/Umbraco.Automate/pull/599.
/// </summary>
public class ConnectionBindingResolverTests
{
    private const string SkodaType = "community.skoda";

    private Mock<IConnectionService> _connectionService = null!;
    private readonly Connection _skoda = CreateConnection("Skoda - Vehicle A", SkodaType);
    private readonly Connection _github = CreateConnection("GitHub", "github");

    [SetUp]
    public void SetUp()
    {
        _connectionService = new Mock<IConnectionService>();
        foreach (var connection in new[] { _skoda, _github })
        {
            _connectionService.Setup(s => s.GetConfiguredConnectionAsync(connection.Id, It.IsAny<CancellationToken>()))
                .ReturnsAsync(CreateConfiguredConnection(connection));
        }
    }

    [Test]
    public async Task ResolveAsync_AllowedConnectionOfTheRightType_ReturnsIt()
    {
        var connection = await ResolveAsync(_skoda.Id.ToString(), _skoda.Id);

        Assert.That(connection.Id, Is.EqualTo(_skoda.Id));
    }

    [Test]
    public async Task ResolveAsync_TrimsTheValueAndMatchesTheTypeCaseInsensitively()
    {
        var connection = await ConnectionBindingResolver.ResolveAsync(
            _connectionService.Object, $"  {_skoda.Id}  ", "COMMUNITY.SKODA", CreateExecutionContext(_skoda.Id), CancellationToken.None);

        Assert.That(connection.Id, Is.EqualTo(_skoda.Id));
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ResolveAsync_EmptyValue_Throws(string value)
    {
        var ex = Assert.ThrowsAsync<ConnectionBindingException>(() => ResolveAsync(value, _skoda.Id));

        Assert.That(ex!.Message, Does.Contain("no value"));
    }

    [Test]
    public void ResolveAsync_ValueIsNotAConnectionId_Throws()
    {
        var ex = Assert.ThrowsAsync<ConnectionBindingException>(() => ResolveAsync("Skoda - Vehicle A", _skoda.Id));

        Assert.That(ex!.Message, Does.Contain("Expected a connection ID"));
    }

    [Test]
    public void ResolveAsync_ConnectionOutsideTheWorkspace_ThrowsWithoutLookingItUp()
    {
        var ex = Assert.ThrowsAsync<ConnectionBindingException>(() => ResolveAsync(_skoda.Id.ToString(), _github.Id));

        Assert.That(ex!.Message, Does.Contain("not allowed"));
        _connectionService.Verify(
            s => s.GetConfiguredConnectionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Test]
    public void ResolveAsync_WithoutAnExecutionContext_Throws()
    {
        var ex = Assert.ThrowsAsync<ConnectionBindingException>(() => ConnectionBindingResolver.ResolveAsync(
            _connectionService.Object, _skoda.Id.ToString(), SkodaType, executionContext: null, CancellationToken.None));

        Assert.That(ex!.Message, Does.Contain("not allowed"));
    }

    [Test]
    public void ResolveAsync_AllowedButMissingConnection_Throws()
    {
        var missing = Guid.NewGuid();

        var ex = Assert.ThrowsAsync<ConnectionBindingException>(() => ResolveAsync(missing.ToString(), missing));

        Assert.That(ex!.Message, Does.Contain("was not found"));
    }

    [Test]
    public void ResolveAsync_ConnectionOfAnotherType_Throws()
    {
        var ex = Assert.ThrowsAsync<ConnectionBindingException>(() => ResolveAsync(_github.Id.ToString(), _github.Id));

        Assert.That(ex!.Message, Does.Contain("requires a connection of type 'community.skoda'"));
    }

    [Test]
    public void ConnectionBindingException_IsTerminalForAutomate()
        // Automate's step error classifier treats InvalidOperationException as a configuration
        // error that is not retried.
        => Assert.That(new ConnectionBindingException("x"), Is.InstanceOf<InvalidOperationException>());

    private Task<ConfiguredConnection> ResolveAsync(string value, params Guid[] allowedConnections)
        => ConnectionBindingResolver.ResolveAsync(
            _connectionService.Object, value, SkodaType, CreateExecutionContext(allowedConnections), CancellationToken.None);
}
