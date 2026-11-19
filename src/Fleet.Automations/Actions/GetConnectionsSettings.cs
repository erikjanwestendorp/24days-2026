using Umbraco.Automate.Core.Settings;

namespace Fleet.Automations.Actions;

/// <summary>
/// Settings for <see cref="GetConnectionsAction"/>.
/// </summary>
public sealed class GetConnectionsSettings
{
    /// <summary>
    /// Gets or sets the connection type alias to filter on (e.g. <c>community.skoda</c>). Empty
    /// returns every connection the automation's workspace may use, whatever its type.
    /// </summary>
    [Field(
        Label = "Connection type",
        Description = "Only return connections of this type. Leave empty to return all connections available in this workspace.",
        EditorUiAlias = ConnectionTypePickerUiAlias)]
    public string? ConnectionType { get; set; }

    /// <summary>
    /// Alias of the property editor UI registered in <c>wwwroot/umbraco-package.json</c>.
    /// </summary>
    internal const string ConnectionTypePickerUiAlias = "Community.Automate.ConnectionTypePicker";
}
