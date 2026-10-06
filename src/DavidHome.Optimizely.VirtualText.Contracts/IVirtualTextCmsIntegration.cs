using Microsoft.AspNetCore.Http;
using DavidHome.Optimizely.VirtualText.Models;

namespace DavidHome.Optimizely.VirtualText.Contracts;

/// <summary>Connects the shared VirtualText runtime to the selected CMS adapter.</summary>
public interface IVirtualTextCmsIntegration
{
    void Initialize();
    VirtualTextRoutedData? GetRoutedData(HttpContext context);
}
