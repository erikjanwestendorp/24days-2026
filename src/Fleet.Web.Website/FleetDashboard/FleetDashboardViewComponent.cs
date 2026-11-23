using Fleet.Data.ContentTypes;
using Microsoft.AspNetCore.Mvc;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Extensions;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Renders the summary and vehicle cards of a Fleet page from its published Vehicle children.
/// The view lives in <c>Views/Shared/Components/FleetDashboard/Default.cshtml</c> of the site.
/// </summary>
public sealed class FleetDashboardViewComponent : ViewComponent
{
    private readonly FleetDashboardBuilder _builder;
    private readonly IDocumentNavigationQueryService _navigationQueryService;
    private readonly IPublishedContentStatusFilteringService _publishedStatusFilteringService;

    public FleetDashboardViewComponent(
        FleetDashboardBuilder builder,
        IDocumentNavigationQueryService navigationQueryService,
        IPublishedContentStatusFilteringService publishedStatusFilteringService)
    {
        _builder = builder;
        _navigationQueryService = navigationQueryService;
        _publishedStatusFilteringService = publishedStatusFilteringService;
    }

    /// <param name="fleet">The Fleet page.</param>
    public IViewComponentResult Invoke(IPublishedContent fleet)
    {
        var vehicles = fleet.Children<Vehicle>(_navigationQueryService, _publishedStatusFilteringService) ?? [];
        return View(_builder.Build(vehicles));
    }
}
