using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Web.Common.ApplicationBuilder;

namespace Fleet.Web.Website.FleetDashboard;

public sealed class FleetDashboardComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.Configure<FleetDashboardOptions>(builder.Config.GetSection(FleetDashboardOptions.SectionName));
        builder.Services.AddSingleton<FleetDashboardBuilder>();
        builder.Services.AddScoped<FleetDashboardService>();

        // Output caching for the live refresh endpoint. The middleware runs after routing, so the
        // [OutputCache] attribute of the endpoint is known.
        builder.Services.AddOutputCache(FleetOutputCache.AddPolicy);
        builder.Services.Configure<UmbracoPipelineOptions>(options => options.AddFilter(
            new UmbracoPipelineFilter("FleetOutputCache") { PostRouting = app => app.UseOutputCache() }));

        builder.AddNotificationAsyncHandler<ContentPublishedNotification, FleetOutputCacheEvictionHandler>();
        builder.AddNotificationAsyncHandler<ContentUnpublishedNotification, FleetOutputCacheEvictionHandler>();
    }
}
