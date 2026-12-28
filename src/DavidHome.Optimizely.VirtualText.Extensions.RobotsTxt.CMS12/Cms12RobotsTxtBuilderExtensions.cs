using DavidHome.Optimizely.VirtualText.Contracts;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection;

public static class Cms12RobotsTxtBuilderExtensions
{
    public static IVirtualTextBuilder AddRobotsTxtCms12Extension(this IVirtualTextBuilder builder, IConfiguration configuration) =>
        builder.AddRobotsTxtExtension(configuration);
}
