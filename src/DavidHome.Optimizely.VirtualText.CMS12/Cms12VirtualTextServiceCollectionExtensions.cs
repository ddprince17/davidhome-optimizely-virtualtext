using DavidHome.Optimizely.VirtualText.Contracts;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection;

public static class Cms12VirtualTextServiceCollectionExtensions
{
    public static IVirtualTextBuilder AddDavidHomeVirtualTextCms12(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddVirtualTextCmsServices();
        return services.AddDavidHomeVirtualText(configuration);
    }
}
