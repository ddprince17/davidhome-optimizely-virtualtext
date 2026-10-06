namespace DavidHome.Optimizely.VirtualText.UI;

public interface IVirtualTextSiteService
{
    IReadOnlyList<VirtualTextSite> List();
    VirtualTextSite? Get(string id);
}

public sealed record VirtualTextSite(string Id, string Name, IReadOnlyList<string> Hosts);
