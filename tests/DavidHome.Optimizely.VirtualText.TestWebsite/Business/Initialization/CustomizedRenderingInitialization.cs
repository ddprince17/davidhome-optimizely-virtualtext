using DavidHome.Optimizely.VirtualText.TestWebsite.Business.Rendering;
using EPiServer.Framework;
using EPiServer.Framework.Initialization;
using EPiServer.ServiceLocation;
using EPiServer.Web;
using EPiServer.Web.Mvc;

namespace DavidHome.Optimizely.VirtualText.TestWebsite.Business.Initialization;

/// <summary>
/// Module for customizing templates and rendering.
/// </summary>
[ModuleDependency(typeof(InitializationModule))]
public class CustomizedRenderingInitialization : IConfigurableModule
{
    public void ConfigureContainer(ServiceConfigurationContext context)
    {
        // Implementations for custom interfaces can be registered here.
        context.ConfigurationComplete += (o, e) =>
            // Register custom implementations that should be used in favour of the default implementations
            context.Services.AddTransient<IContentRenderer, ErrorHandlingContentRenderer>()
                .AddSingleton<AlloyContentAreaItemRenderer, AlloyContentAreaItemRenderer>();
    }

    public void Initialize(InitializationEngine context) =>
        TemplateEvents(context).TemplateResolved += TemplateCoordinator.OnTemplateResolved;

    public void Uninitialize(InitializationEngine context) =>
        TemplateEvents(context).TemplateResolved -= TemplateCoordinator.OnTemplateResolved;

    private static ITemplateResolverEvents TemplateEvents(InitializationEngine context) =>
#if NET8_0
        context.Locate.Advanced.GetInstance<ITemplateResolverEvents>();
#else
        context.Services.GetRequiredService<ITemplateResolverEvents>();
#endif
}
