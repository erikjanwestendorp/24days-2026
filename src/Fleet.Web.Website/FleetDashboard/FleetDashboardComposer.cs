using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace Fleet.Web.Website.FleetDashboard;

public sealed class FleetDashboardComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.Configure<FleetDashboardOptions>(builder.Config.GetSection(FleetDashboardOptions.SectionName));
        builder.Services.AddSingleton<FleetDashboardBuilder>();
        builder.Services.AddScoped<FleetDashboardService>();
    }
}
