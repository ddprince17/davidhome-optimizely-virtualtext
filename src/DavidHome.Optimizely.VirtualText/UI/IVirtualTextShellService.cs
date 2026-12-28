using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace DavidHome.Optimizely.VirtualText.UI;

public enum VirtualTextShellComponent { Resources, CommonSettings, Navigation, NavigationWrapper }
public sealed record VirtualTextShellRenderOptions(bool RenderNavigation = true, bool Fullscreen = false, string? Style = null);

public interface IVirtualTextShellService
{
    Task ProcessAsync(VirtualTextShellComponent component, HttpContext httpContext, TagHelperContext context, TagHelperOutput output, VirtualTextShellRenderOptions options);
}
