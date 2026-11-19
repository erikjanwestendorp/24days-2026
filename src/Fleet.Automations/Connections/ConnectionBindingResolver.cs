using Umbraco.Automate.Core.Connections;
using Umbraco.Automate.Core.Execution;

namespace Fleet.Automations.Connections;

/// <summary>
/// Resolves a connection from a step setting that holds a connection ID, typically bound with
/// <c>${ loop.item.id }</c> inside a For Each over Get Connections.
/// </summary>
/// <remarks>
/// <para>
/// Temporary workaround for https://github.com/umbraco/Umbraco.Automate/pull/599, which adds a
/// connection binding to the step itself. Until that ships, an action opts in by exposing a
/// <c>Connection</c> setting with <c>SupportsBindings = true</c> and calling this resolver.
/// </para>
/// <para>
/// Applies the same run-time checks as the PR's <c>StepConnectionResolver</c>: the value must be
/// a connection ID, the connection must be allowed in the automation's workspace, it must exist
/// and it must be of the action's connection type. Any failure throws
/// <see cref="ConnectionBindingException"/> rather than falling back to the step's own
/// connection, so a binding that goes wrong never silently runs against a different connection.
/// </para>
/// </remarks>
internal static class ConnectionBindingResolver
{
    /// <summary>
    /// Resolves the connection identified by <paramref name="value"/>.
    /// </summary>
    /// <param name="connectionService">The Automate connection service.</param>
    /// <param name="value">The setting's value, after bindings were resolved.</param>
    /// <param name="connectionTypeAlias">The connection type the action requires.</param>
    /// <param name="executionContext">The run's execution context, which carries the workspace's allowed connections.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The configured connection, with decrypted settings.</returns>
    /// <exception cref="ConnectionBindingException">The value could not be resolved to an allowed connection.</exception>
    public static async Task<ConfiguredConnection> ResolveAsync(
        IConnectionService connectionService,
        string value,
        string connectionTypeAlias,
        AutomationExecutionContext? executionContext,
        CancellationToken cancellationToken)
    {
        var resolved = value.Trim();

        if (resolved.Length == 0)
        {
            throw new ConnectionBindingException("The Connection setting resolved to no value.");
        }

        if (!Guid.TryParse(resolved, out var connectionId))
        {
            throw new ConnectionBindingException(
                $"The Connection setting resolved to '{resolved}'. Expected a connection ID, such as ${{ loop.item.id }}.");
        }

        // Check the workspace first, so a connection outside the workspace is reported the same
        // way whether or not it exists — the step does not learn about connections it cannot use.
        if (executionContext is null || !executionContext.AllowedConnections.Contains(connectionId))
        {
            throw new ConnectionBindingException(
                $"Connection '{connectionId}' is not allowed in this automation's workspace.");
        }

        var connection = await connectionService.GetConfiguredConnectionAsync(connectionId, cancellationToken)
            ?? throw new ConnectionBindingException($"Connection '{connectionId}' was not found.");

        if (!string.Equals(connection.Type, connectionTypeAlias, StringComparison.OrdinalIgnoreCase))
        {
            throw new ConnectionBindingException(
                $"Connection '{connection.Name}' is of type '{connection.Type}', but this action requires a connection of type '{connectionTypeAlias}'.");
        }

        return connection;
    }
}
