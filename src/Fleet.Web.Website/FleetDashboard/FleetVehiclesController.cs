using Fleet.Web.Website.FleetAccess;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Live refresh of the Fleet page: <c>GET /api/fleet/vehicles?fleet={key}</c> returns the same JSON as the
/// page's data island. It reads published content only and never calls a manufacturer's API.
/// </summary>
/// <remarks>
/// <para>
/// The JSON holds the exact locations of the cars, so only fleet staff get it (<see cref="FleetAccessService"/>):
/// 401 without a logged-in member, 403 for a member outside the fleet staff group. The check runs on every
/// request; the response is never cached (an output cache would serve a cached response before the check).
/// </para>
/// <para>
/// Building the model is cheap: it reads the in-memory published content cache.
/// </para>
/// </remarks>
[ApiController]
[Route(RoutePath)]
public sealed class FleetVehiclesController : ControllerBase
{
    public const string RoutePath = "api/fleet/vehicles";

    private readonly FleetDashboardService _dashboardService;
    private readonly FleetAccessService _accessService;

    public FleetVehiclesController(FleetDashboardService dashboardService, FleetAccessService accessService)
    {
        _dashboardService = dashboardService;
        _accessService = accessService;
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get([FromQuery] Guid fleet)
    {
        switch (await _accessService.CheckAsync())
        {
            case FleetAccessResult.NotLoggedIn:
                return StatusCode(StatusCodes.Status401Unauthorized);
            case FleetAccessResult.Forbidden:
                return StatusCode(StatusCodes.Status403Forbidden);
        }

        var dashboard = fleet == Guid.Empty ? null : await _dashboardService.GetDashboardAsync(fleet);
        return dashboard is null
            ? NotFound()
            : Content(FleetDashboardJson.Serialize(dashboard), "application/json");
    }

    /// <summary>URL of the endpoint for a Fleet page, relative to the site root.</summary>
    public static string GetUrl(Guid fleetKey) => $"/{RoutePath}?fleet={fleetKey}";
}
