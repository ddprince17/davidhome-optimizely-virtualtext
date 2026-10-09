using DavidHome.Optimizely.VirtualText.Core.Services;
using DavidHome.Optimizely.VirtualText.Models;
using EPiServer.Core;
using EPiServer.Core.Routing;
using EPiServer.Core.Routing.Pipeline;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextPartialRouter(IServiceScopeFactory scopes, IHttpContextAccessor contexts)
    : IPartialRouter<IContent, VirtualTextRoutedData>
{
    public object? RoutePartial(IContent content, UrlResolverContext context)
    {
        using var siteScope = scopes.CreateScope();
        var sites = siteScope.ServiceProvider.GetRequiredService<VirtualTextCmsSiteService>();
        var start = sites.GetStartPageByContent(content.ContentLink);
        if (ContentReference.IsNullOrEmpty(start) || !start!.CompareToIgnoreWorkID(content.ContentLink))
        {
            return null;
        }

        var id = sites.GetIdByContent(content.ContentLink);
        var request = contexts.HttpContext;
        var path = context.RemainingSegments.ToString();
        var data = Task.Run(async () =>
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<VirtualTextFileResolver>().ResolveAsync(path, id,
                request?.Request.Host.Value, request?.RequestAborted ?? CancellationToken.None).ConfigureAwait(false);
        }).GetAwaiter().GetResult();
        if (data is not null)
        {
            context.RemainingSegments = ReadOnlyMemory<char>.Empty;
        }

        return data;
    }

    public PartialRouteData? GetPartialVirtualPath(VirtualTextRoutedData content, UrlGeneratorContext context)
    {
        if (string.IsNullOrWhiteSpace(content.SiteId) || string.IsNullOrEmpty(content.FileLocation?.VirtualPath))
        {
            return null;
        }

        using var scope = scopes.CreateScope();
        var start = scope.ServiceProvider.GetRequiredService<VirtualTextCmsSiteService>().GetStartPage(content.SiteId);
        return ContentReference.IsNullOrEmpty(start) ? null : new PartialRouteData { BasePathRoot = start, PartialVirtualPath = content.FileLocation.VirtualPath };
    }
}
