using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;

namespace Fleet.Automations.Skoda.Compose;

public class SkodaComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        builder.AddSkodaAutomate();
    }
}