using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Core.Models;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.AspNetCore.Builder;

internal static class VirtualTextCoreAppBuilderExtensions
{
    public static IVirtualTextAppBuilder UseDavidHomeVirtualTextCore(this IApplicationBuilder app)
    {
        app.ApplicationServices.GetRequiredService<IVirtualTextCmsIntegration>().Initialize();
        return new VirtualTextAppBuilder { Builder = app };
    }
}
