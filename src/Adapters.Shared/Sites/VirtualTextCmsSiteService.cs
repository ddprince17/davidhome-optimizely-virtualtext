using DavidHome.Optimizely.VirtualText.UI;
using EPiServer.Core;
#if CMS12
using EPiServer.Web;
using NativeRepository = EPiServer.Web.ISiteDefinitionRepository;
using NativeResolver = EPiServer.Web.ISiteDefinitionResolver;
using NativeSite = EPiServer.Web.SiteDefinition;
#else
using EPiServer.Applications;
using NativeRepository = EPiServer.Applications.IApplicationRepository;
using NativeResolver = EPiServer.Applications.IApplicationResolver;
using NativeSite = EPiServer.Applications.Application;
#endif

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextCmsSiteService(NativeRepository repository, NativeResolver resolver) : IVirtualTextSiteService
{
    public IReadOnlyList<VirtualTextSite> List() => repository.List().OrderBy(site => site.Name).Select(Map).OfType<VirtualTextSite>().ToArray();
    public VirtualTextSite? Get(string id) => Map(GetNative(id));
    public string? GetIdByContent(ContentReference content) => Map(resolver.GetByContent(content, false))?.Id;
    public ContentReference? GetStartPageByContent(ContentReference content) => StartPage(resolver.GetByContent(content, false));
    public ContentReference? GetStartPage(string id) => StartPage(GetNative(id));

    private NativeSite? GetNative(string id)
    {
#if CMS12
        return Guid.TryParse(id, out var guid) && guid != Guid.Empty ? repository.Get(guid) : null;
#else
        return string.IsNullOrWhiteSpace(id) ? null : repository.Get(id);
#endif
    }

    private static ContentReference? StartPage(NativeSite? site) =>
#if CMS12
        site?.StartPage;
#else
        (site as IRoutableApplication)?.EntryPoint;
#endif

    public static VirtualTextSite? Map(NativeSite? site)
    {
        if (site is null)
        {
            return null;
        }
#if CMS12
        if (site.Id == Guid.Empty)
        {
            return null;
        }

        return new(site.Id.ToString("N"), site.Name, site.Hosts.Select(host => host.Name)
#else
        return new(site.Name, site.DisplayName, (site as IRoutableApplication)?.Hosts.Select(host => host.Authority)
#endif
            .Where(host => !string.IsNullOrWhiteSpace(host)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray() ?? []);
    }
}
