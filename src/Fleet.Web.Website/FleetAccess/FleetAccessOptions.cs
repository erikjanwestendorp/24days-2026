namespace Fleet.Web.Website.FleetAccess;

/// <summary>
/// Who may see the Fleet dashboard, bound from <c>Fleet:Access</c>.
/// </summary>
public sealed class FleetAccessOptions
{
    public const string SectionName = "Fleet:Access";

    /// <summary>
    /// Member group of the fleet staff. Only its members see the dashboard and the live refresh endpoint
    /// with the exact locations of the cars. The group is created at startup when it does not exist.
    /// </summary>
    public string MemberGroup { get; set; } = "Wagenpark";

    /// <summary>
    /// A member that is created at startup, <b>in Development only</b>, so the dashboard can be tried
    /// right away. Configure it in <c>appsettings.Development.json</c> only; leave it out elsewhere.
    /// </summary>
    public FleetDemoMemberOptions? DemoMember { get; set; }
}

public sealed class FleetDemoMemberOptions
{
    public string Email { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;
}
