using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Models;

namespace DavidHome.Optimizely.VirtualText.Core.Services;

/// <summary>Chooses a site's exact host, wildcard, site default, then global default.</summary>
public sealed class VirtualTextFileResolver(IVirtualFileLocationService locations)
{
    public async Task<VirtualTextRoutedData?> ResolveAsync(string path, string? siteId, string? host, CancellationToken cancellationToken = default)
    {
        var query = new VirtualFileLocationQuery { VirtualPaths = [path] };
        var hasHost = !string.IsNullOrEmpty(host);
        VirtualFileLocation? wildcard = null, siteDefault = null, globalDefault = null;
        PagedResult<VirtualFileLocation> page;
        do
        {
            page = await locations.QueryFileLocationsAsync(query, cancellationToken);
            foreach (var location in page.Items)
            {
                if (string.IsNullOrEmpty(location.SiteId))
                {
                    globalDefault ??= location;
                }
                if (!string.Equals(location.SiteId, siteId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (hasHost && string.Equals(location.HostName, host, StringComparison.OrdinalIgnoreCase))
                {
                    return new VirtualTextRoutedData { SiteId = siteId, FileLocation = location };
                }
                if (location.HostName == "*")
                {
                    wildcard ??= location;
                }
                if (string.IsNullOrEmpty(location.HostName))
                {
                    siteDefault ??= location;
                }
            }
            query = query with { PageNumber = query.PageNumber + 1 };
        } while (page.HasMore && (hasHost || siteDefault is null));

        var chosen = (hasHost ? wildcard : null) ?? siteDefault ?? globalDefault;
        return chosen is null ? null : new VirtualTextRoutedData { SiteId = siteId, FileLocation = chosen };
    }
}
