using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Live refresh of the Fleet page: <c>GET /api/fleet/vehicles?fleet={key}</c> returns the same JSON as the
/// page's data island. It reads published content only and never calls a manufacturer's API.
/// </summary>
/// <remarks>
/// Responses are output-cached for <see cref="FleetOutputCache.Duration"/> per Fleet page, and evicted as
/// soon as a Fleet or Vehicle node is published (see <see cref="FleetOutputCacheEvictionHandler"/>).
/// </remarks>
[ApiController]
[Route(RoutePath)]
public sealed class FleetVehiclesController : ControllerBase
{
    public const string RoutePath = "api/fleet/vehicles";

    private readonly FleetDashboardService _dashboardService;

    public FleetVehiclesController(FleetDashboardService dashboardService) => _dashboardService = dashboardService;

    [HttpGet]
    [OutputCache(PolicyName = FleetOutputCache.PolicyName)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get([FromQuery] Guid fleet)
    {
        var dashboard = fleet == Guid.Empty ? null : await _dashboardService.GetDashboardAsync(fleet);
        return dashboard is null
            ? NotFound()
            : Content(FleetDashboardJson.Serialize(dashboard), "application/json");
    }

    /// <summary>URL of the endpoint for a Fleet page, relative to the site root.</summary>
    public static string GetUrl(Guid fleetKey) => $"/{RoutePath}?fleet={fleetKey}";
}
