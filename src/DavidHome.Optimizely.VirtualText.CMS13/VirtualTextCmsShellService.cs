using DavidHome.Optimizely.VirtualText.UI;
using EPiServer.Shell.UI.Helpers.Internal;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextCmsShellService : IVirtualTextShellService
{
    public Task ProcessAsync(VirtualTextShellComponent component, HttpContext httpContext, TagHelperContext context, TagHelperOutput output, VirtualTextShellRenderOptions options)
    {
        var services = httpContext.RequestServices;
        TagHelper helper = component switch
        {
            VirtualTextShellComponent.Resources => ActivatorUtilities.CreateInstance<ResourcesTagHelper>(services),
            VirtualTextShellComponent.CommonSettings => ActivatorUtilities.CreateInstance<CommonSettingsTagHelper>(services),
            VirtualTextShellComponent.Navigation => CreateNavigation(services, options),
            VirtualTextShellComponent.NavigationWrapper => new PlatformNavigationWrapperTagHelper
            {
                RenderNavigation = options.RenderNavigation, Fullscreen = options.Fullscreen, Style = options.Style
            },
            _ => throw new ArgumentOutOfRangeException(nameof(component))
        };
        return helper.ProcessAsync(context, output);
    }

    private static TagHelper CreateNavigation(IServiceProvider services, VirtualTextShellRenderOptions options)
    {
        var helper = ActivatorUtilities.CreateInstance<PlatformNavigationTagHelper>(services);
        helper.RenderNavigation = options.RenderNavigation;
        return helper;
    }
}
