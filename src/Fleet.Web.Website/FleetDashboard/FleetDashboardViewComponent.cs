using Fleet.Web.Website.FleetAccess;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Renders the summary and vehicle cards of a Fleet page from its published Vehicle children.
/// The views live in <c>Views/Shared/Components/FleetDashboard/</c> of the site.
/// </summary>
/// <remarks>
/// Umbraco public access keeps visitors outside the fleet staff away from the page. Should public access be
/// missing (it is configured per environment), the dashboard still shows no data to them: the
/// <c>Restricted</c> view is rendered instead and a warning is logged.
/// </remarks>
public sealed class FleetDashboardViewComponent : ViewComponent
{
    private readonly FleetDashboardService _dashboardService;
    private readonly FleetAccessService _accessService;
    private readonly ILogger<FleetDashboardViewComponent> _logger;

    public FleetDashboardViewComponent(
        FleetDashboardService dashboardService,
        FleetAccessService accessService,
        ILogger<FleetDashboardViewComponent> logger)
    {
        _dashboardService = dashboardService;
        _accessService = accessService;
        _logger = logger;
    }

    /// <param name="fleet">The Fleet page.</param>
    public async Task<IViewComponentResult> InvokeAsync(IPublishedContent fleet)
    {
        var access = await _accessService.CheckAsync();
        if (access != FleetAccessResult.Allowed)
        {
            _logger.LogWarning(
                "Fleet page {FleetKey} was requested without fleet staff access ({Access}); check its public access settings",
                fleet.Key,
                access);
            return View("Restricted", access);
        }

        // Personal data: keep it out of the browser cache and shared caches (and off the back button after logging out).
        HttpContext.Response.Headers.CacheControl = "no-store";
        return View(_dashboardService.GetDashboard(fleet));
    }
}
