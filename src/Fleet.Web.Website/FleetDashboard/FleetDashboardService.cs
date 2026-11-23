using Fleet.Data.ContentTypes;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Extensions;
using FleetPage = Fleet.Data.ContentTypes.Fleet;

namespace Fleet.Web.Website.FleetDashboard;

/// <summary>
/// Builds the dashboard of a Fleet page from its published Vehicle children. Used by the page
/// (<see cref="FleetDashboardViewComponent"/>) and by the live refresh endpoint (<see cref="FleetVehiclesController"/>),
/// so both always return the same data.
/// </summary>
public sealed class FleetDashboardService
{
    private readonly FleetDashboardBuilder _builder;
    private readonly IPublishedContentCache _contentCache;
    private readonly IDocumentNavigationQueryService _navigationQueryService;
    private readonly IPublishedContentStatusFilteringService _publishedStatusFilteringService;

    public FleetDashboardService(
        FleetDashboardBuilder builder,
        IPublishedContentCache contentCache,
        IDocumentNavigationQueryService navigationQueryService,
        IPublishedContentStatusFilteringService publishedStatusFilteringService)
    {
        _builder = builder;
        _contentCache = contentCache;
        _navigationQueryService = navigationQueryService;
        _publishedStatusFilteringService = publishedStatusFilteringService;
    }

    public FleetDashboardModel GetDashboard(IPublishedContent fleet)
    {
        var vehicles = fleet.Children<Vehicle>(_navigationQueryService, _publishedStatusFilteringService) ?? [];
        return _builder.Build(vehicles) with { FleetKey = fleet.Key };
    }

    /// <summary>The dashboard of the published Fleet page with this key, or <c>null</c> when there is none.</summary>
    public async Task<FleetDashboardModel?> GetDashboardAsync(Guid fleetKey)
        => await _contentCache.GetByIdAsync(fleetKey, preview: false) is FleetPage fleet ? GetDashboard(fleet) : null;
}
