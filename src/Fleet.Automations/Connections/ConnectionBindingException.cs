namespace Fleet.Automations.Connections;

/// <summary>
/// Thrown when a bound connection setting cannot be turned into a connection the step may use.
/// Derives from <see cref="InvalidOperationException"/> so Automate's step error classifier
/// treats it as a terminal configuration error: retrying cannot help.
/// </summary>
/// <remarks>
/// Mirrors <c>ConnectionBindingException</c> from https://github.com/umbraco/Umbraco.Automate/pull/599.
/// </remarks>
internal sealed class ConnectionBindingException : InvalidOperationException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionBindingException"/> class.
    /// </summary>
    /// <param name="message">The message describing why the connection could not be used.</param>
    public ConnectionBindingException(string message)
        : base(message)
    {
    }
}
