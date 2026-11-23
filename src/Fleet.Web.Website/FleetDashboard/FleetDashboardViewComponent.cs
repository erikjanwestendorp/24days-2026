using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Renders the summary and vehicle cards of a Fleet page from its published Vehicle children.
/// The view lives in <c>Views/Shared/Components/FleetDashboard/Default.cshtml</c> of the site.
/// </summary>
public sealed class FleetDashboardViewComponent : ViewComponent
{
    private readonly FleetDashboardService _dashboardService;

    public FleetDashboardViewComponent(FleetDashboardService dashboardService) => _dashboardService = dashboardService;

    /// <param name="fleet">The Fleet page.</param>
    public IViewComponentResult Invoke(IPublishedContent fleet) => View(_dashboardService.GetDashboard(fleet));
}
