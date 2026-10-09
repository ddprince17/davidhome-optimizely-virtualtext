using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Models;
using DavidHome.Optimizely.VirtualText.UI;
using EPiServer.Core;
using EPiServer.Core.Routing;
using EPiServer.Core.Routing.Pipeline;
using EPiServer.Core.Routing.Pipeline.Internal;
using EPiServer.DataAbstraction;
using EPiServer.Framework;
using EPiServer.Framework.Initialization;
using EPiServer.Framework.Web;
using EPiServer.Web.Routing.Matching;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextCmsIntegration(IServiceProvider services, IOptions<VirtualTextUiOptions> modules) : IVirtualTextCmsIntegration
{
    private readonly object _gate = new();
    private bool _initialized;
    private bool _waiting;

    public VirtualTextRoutedData? GetRoutedData(HttpContext context) =>
        context.Features.Get<IContentRouteFeature>()?.RoutedContentData?.PartialRoutedObject as VirtualTextRoutedData;

    public void Initialize()
    {
        lock (_gate)
        {
            if (_initialized)
            {
                return;
            }

            var engine = services.GetService<InitializationEngine>();
            if (engine is not null && engine.InitializationState is not (InitializationState.InitializeComplete or InitializationState.WaitingBeginRequest or InitializationState.Initialized))
            {
                if (!_waiting)
                {
                    engine.InitComplete += (_, _) => Initialize();
                    _waiting = true;
                }
                return;
            }
            var parts = services.GetRequiredService<ApplicationPartManager>();
            foreach (var assembly in modules.Value.Modules.Select(type => type.Assembly).Append(typeof(VirtualTextCmsController).Assembly).Distinct())
            {
                foreach (var part in ApplicationPartFactory.GetApplicationPartFactory(assembly).GetApplicationParts(assembly))
                {
                    if (!parts.ApplicationParts.Any(existing => existing.GetType() == part.GetType() && existing.Name == part.Name))
                    {
                        parts.ApplicationParts.Add(part);
                    }
                }
            }

            services.GetRequiredService<ITemplateRepository>().AddTemplates(typeof(VirtualTextRoutedData), new TemplateModel
            {
                ModelType = typeof(VirtualTextRoutedData), TemplateType = typeof(VirtualTextCmsController), Name = nameof(VirtualTextCmsController),
                TemplateTypeCategory = TemplateTypeCategories.MvcController, AvailableWithoutTag = true
            });
            services.GetRequiredService<PartialRouteHandler>().RegisterPartialRouter(new PartialRouter<IContent, VirtualTextRoutedData>(services.GetRequiredService<VirtualTextPartialRouter>()));
            var pipelines = services.GetRequiredService<UrlResolverPipelineRegistry>();
            pipelines.All.Add(VirtualTextRoutingPipeline.Create());
            _initialized = true;
        }
    }
}
