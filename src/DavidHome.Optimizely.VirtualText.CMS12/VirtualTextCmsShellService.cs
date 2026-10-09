using DavidHome.Optimizely.VirtualText.UI;
using EPiServer.Shell.Navigation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextCmsShellService : IVirtualTextShellService
{
    public Task ProcessAsync(VirtualTextShellComponent component, HttpContext httpContext, TagHelperContext context, TagHelperOutput output, VirtualTextShellRenderOptions options)
    {
        switch (component)
        {
            case VirtualTextShellComponent.Navigation:
                output.TagName = null;
                if (options.RenderNavigation)
                {
                    output.Content.SetHtmlContent(MenuHelper.CreatePlatformNavigationMenu());
                }

                break;
            case VirtualTextShellComponent.NavigationWrapper:
                output.TagName = options.RenderNavigation ? "div" : null;
                if (options.RenderNavigation)
                {
                    output.Attributes.SetAttribute("class", options.Fullscreen ? "epi-pn-navigation--fullscreen-fixed-adjust" : "epi-pn-navigation--fixed-adjust");
                    if (options.Style is not null)
                    {
                        output.Attributes.SetAttribute("style", options.Style);
                    }
                }
                break;
            case VirtualTextShellComponent.Resources:
            case VirtualTextShellComponent.CommonSettings:
                // CMS12's navigation helper includes its CSS, scripts and menu settings.
                output.SuppressOutput();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(component));
        }
        return Task.CompletedTask;
    }
}
