using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.UI;
using DavidHome.Optimizely.VirtualText.Integration;
using EPiServer.Shell.Modules;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

internal static class VirtualTextCmsRegistration
{
    public static IServiceCollection AddVirtualTextCmsServices(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddTransient<VirtualTextCmsSiteService>();
        services.TryAddTransient<IVirtualTextSiteService>(provider => provider.GetRequiredService<VirtualTextCmsSiteService>());
        services.TryAddSingleton<IVirtualTextCmsIntegration, VirtualTextCmsIntegration>();
        services.TryAddSingleton<VirtualTextPartialRouter>();
        services.TryAddTransient<VirtualTextStartPageStep>();
        services.TryAddTransient<VirtualTextRoutedDataStep>();
        services.TryAddTransient<IVirtualTextPermissionService, VirtualTextCmsPermissionService>();
        services.TryAddSingleton<IVirtualTextModuleService, VirtualTextCmsModuleService>();
        services.TryAddSingleton<IVirtualTextShellService, VirtualTextCmsShellService>();
        services.AddOptions<ProtectedModuleOptions>().Configure<IOptions<VirtualTextUiOptions>>((native, options) =>
        {
            foreach (var name in options.Value.Modules.Select(type => type.Assembly.GetName().Name!).Distinct())
            {
                if (!native.Items.Any(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    native.Items.Add(new ModuleDetails { Name = name });
                }
            }
        });
        services.AddOptions<MvcOptions>().Configure<IVirtualTextModuleService>((options, modules) => options.Conventions.Add(new VirtualTextModuleRouteConvention(modules)));
        services.AddControllersWithViews();
        return services;
    }
}
