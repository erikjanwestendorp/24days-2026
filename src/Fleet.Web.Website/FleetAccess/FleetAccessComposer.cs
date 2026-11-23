using Microsoft.Extensions.DependencyInjection;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;

namespace Fleet.Web.Website.FleetAccess;

public sealed class FleetAccessComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.Services.Configure<FleetAccessOptions>(builder.Config.GetSection(FleetAccessOptions.SectionName));
        builder.Services.AddScoped<FleetAccessService>();
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, FleetAccessInitializer>();
    }
}
