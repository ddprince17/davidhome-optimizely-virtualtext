using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Models;

namespace DavidHome.Optimizely.VirtualText.Core.Services;

/// <summary>Chooses a site's exact host, wildcard, site default, then global default.</summary>
public sealed class VirtualTextFileResolver(IVirtualFileLocationService locations)
{
    public async Task<VirtualTextRoutedData?> ResolveAsync(string path, string? siteId, string? host, CancellationToken cancellationToken = default)
    {
        var result = await locations.QueryFileLocationsAsync(new VirtualFileLocationQuery { VirtualPaths = [path] }, cancellationToken);
        var siteLocations = result.Items.Where(location => string.Equals(location.SiteId, siteId, StringComparison.OrdinalIgnoreCase)).ToArray();
        var chosen = (!string.IsNullOrEmpty(host)
            ? siteLocations.FirstOrDefault(location => string.Equals(location.HostName, host, StringComparison.OrdinalIgnoreCase))
                ?? siteLocations.FirstOrDefault(location => location.HostName == "*")
            : null)
            ?? siteLocations.FirstOrDefault(location => string.IsNullOrEmpty(location.HostName))
            ?? result.Items.FirstOrDefault(location => string.IsNullOrEmpty(location.SiteId));
        return chosen is null ? null : new VirtualTextRoutedData { SiteId = siteId, FileLocation = chosen };
    }
}
