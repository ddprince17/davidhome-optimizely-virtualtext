using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace DavidHome.Optimizely.VirtualText.UI;

public abstract class VirtualTextShellTagHelper(IVirtualTextShellService shell) : TagHelper
{
    protected abstract VirtualTextShellComponent Component { get; }
    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;
    public bool RenderNavigation { get; set; } = true;
    public bool Fullscreen { get; set; }
    public string? Style { get; set; }
    public override Task ProcessAsync(TagHelperContext context, TagHelperOutput output) =>
        shell.ProcessAsync(Component, ViewContext.HttpContext, context, output, new(RenderNavigation, Fullscreen, Style));
}

[HtmlTargetElement("virtualtext-resources")]
public sealed class VirtualTextResourcesTagHelper(IVirtualTextShellService shell) : VirtualTextShellTagHelper(shell)
{
    protected override VirtualTextShellComponent Component => VirtualTextShellComponent.Resources;
}
[HtmlTargetElement("virtualtext-common-settings")]
public sealed class VirtualTextCommonSettingsTagHelper(IVirtualTextShellService shell) : VirtualTextShellTagHelper(shell)
{
    protected override VirtualTextShellComponent Component => VirtualTextShellComponent.CommonSettings;
}
[HtmlTargetElement("virtualtext-platform-navigation")]
public sealed class VirtualTextNavigationTagHelper(IVirtualTextShellService shell) : VirtualTextShellTagHelper(shell)
{
    protected override VirtualTextShellComponent Component => VirtualTextShellComponent.Navigation;
}
[HtmlTargetElement("virtualtext-platform-navigation-wrapper")]
public sealed class VirtualTextNavigationWrapperTagHelper(IVirtualTextShellService shell) : VirtualTextShellTagHelper(shell)
{
    protected override VirtualTextShellComponent Component => VirtualTextShellComponent.NavigationWrapper;
}
