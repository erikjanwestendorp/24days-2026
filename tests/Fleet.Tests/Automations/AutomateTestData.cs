using System.Reflection;
using Moq;
using Umbraco.Automate.Core.Connections;
using Umbraco.Automate.Core.Execution;

namespace Fleet.Tests.Automations;

/// <summary>
/// Builders for Umbraco Automate types used across the Automations tests.
/// </summary>
internal static class AutomateTestData
{
    public static Connection CreateConnection(string name, string type) => new()
    {
        Id = Guid.NewGuid(),
        Alias = name.ToLowerInvariant().Replace(' ', '-'),
        Name = name,
        Type = type,
        Settings = new Dictionary<string, object?> { ["apiKey"] = "secret" },
    };

    /// <summary>
    /// Creates a <see cref="ConfiguredConnection"/>, as <see cref="IConnectionService.GetConfiguredConnectionAsync"/>
    /// returns it. Its constructor is internal to Umbraco.Automate.Core (only its own test harness may
    /// call it), so it is invoked through reflection here.
    /// </summary>
    public static ConfiguredConnection CreateConfiguredConnection(Connection connection, object? settings = null)
        => (ConfiguredConnection)Activator.CreateInstance(
            typeof(ConfiguredConnection),
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            args: [connection, Mock.Of<IConnectionType>(t => t.Alias == connection.Type), settings],
            culture: null)!;

    public static AutomationExecutionContext CreateExecutionContext(params Guid[] allowedConnections) => new()
    {
        ServiceAccountKey = Guid.NewGuid(),
        WorkspaceId = Guid.NewGuid(),
        WorkspaceName = "Workspace",
        AutomationId = Guid.NewGuid(),
        AutomationName = "Automation",
        RunId = Guid.NewGuid(),
        InitiatorType = "Manual",
        AllowedConnections = allowedConnections,
    };
}
