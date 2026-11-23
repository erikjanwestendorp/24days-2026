using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Security;

namespace Fleet.Web.Website.FleetAccess;

public enum FleetAccessResult
{
    /// <summary>A member of the fleet staff group.</summary>
    Allowed,

    /// <summary>Nobody is logged in.</summary>
    NotLoggedIn,

    /// <summary>A member is logged in, but not in the fleet staff group.</summary>
    Forbidden,
}

/// <summary>
/// Decides whether the current visitor may see the Fleet dashboard: only logged-in members of the group in
/// <see cref="FleetAccessOptions.MemberGroup"/>.
/// </summary>
/// <remarks>
/// Umbraco public access protects the Fleet page itself (configured per environment in the backoffice).
/// This check is in code, so the live refresh endpoint is protected too, and the page shows no data when
/// public access was forgotten. Without a configured group nobody gets access (fail closed).
/// </remarks>
public sealed class FleetAccessService
{
    private readonly IMemberManager _memberManager;
    private readonly FleetAccessOptions _options;

    public FleetAccessService(IMemberManager memberManager, IOptions<FleetAccessOptions> options)
    {
        _memberManager = memberManager;
        _options = options.Value;
    }

    public async Task<FleetAccessResult> CheckAsync()
    {
        if (!_memberManager.IsLoggedIn())
        {
            return FleetAccessResult.NotLoggedIn;
        }

        if (string.IsNullOrWhiteSpace(_options.MemberGroup))
        {
            return FleetAccessResult.Forbidden;
        }

        return await _memberManager.IsMemberAuthorizedAsync(allowGroups: [_options.MemberGroup])
            ? FleetAccessResult.Allowed
            : FleetAccessResult.Forbidden;
    }
}
