using DavidHome.Optimizely.VirtualText.Models;
using EPiServer.Core;
using EPiServer.Core.Routing;
using EPiServer.Core.Routing.Internal;
using EPiServer.Core.Routing.Pipeline;
using EPiServer.Core.Routing.Pipeline.Internal;

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextStartPageStep(VirtualTextCmsSiteService sites) : IUrlResolverPipelineStep
{
    public RoutingState Resolve(UrlResolverContext context, UrlResolverOptions options) =>
        context.Content is { } content && sites.GetStartPageByContent(content.ContentLink)?.CompareToIgnoreWorkID(content.ContentLink) == true
            ? RoutingState.Continue : RoutingState.Abort;
}

public sealed class VirtualTextRoutedDataStep : IUrlResolverPipelineStep
{
    public RoutingState Resolve(UrlResolverContext context, UrlResolverOptions options) =>
        context.GetPartialRoutedObject() is VirtualTextRoutedData ? RoutingState.Done : RoutingState.Abort;
}

public static class VirtualTextRoutingPipeline
{
    public static PipelineDefinition Create()
    {
#if CMS12
        var root = (Func<EPiServer.Web.SiteDefinition, ContentReference>)(site => site.StartPage);
#else
        var root = RoutingEntryPoint.StartPage;
#endif
        return new PipelineDefinition("VirtualTextRoute", RouteContextMode.Default)
        {
            new PipelineStepDefinition { Type = typeof(HostUrlResolverPipelineStep) },
            new PipelineStepDefinition { Type = typeof(LanguageUrlResolverPipelineStep), CustomArguments = [false] },
            new PipelineStepDefinition { Type = typeof(HierarchicalUrlResolverPipelineStep), CustomArguments = [true, root] },
            new PipelineStepDefinition { Type = typeof(VirtualTextStartPageStep) },
            new PipelineStepDefinition { Type = typeof(PartialUrlResolverPipelineStep) },
            new PipelineStepDefinition { Type = typeof(VirtualTextRoutedDataStep) }
        };
    }
}
