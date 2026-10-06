using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Core.Models;
using DavidHome.Optimizely.VirtualText.Core.Services;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

internal static class VirtualTextCoreServiceCollectionExtensions
{
    public static IVirtualTextBuilder AddDavidHomeVirtualTextCore(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddTransient<VirtualTextFileResolver>();
        services.TryAddTransient<IVirtualFileBridgeService, VirtualFileBridgeService>();
        return new VirtualTextBuilder { Services = services };
    }
}
