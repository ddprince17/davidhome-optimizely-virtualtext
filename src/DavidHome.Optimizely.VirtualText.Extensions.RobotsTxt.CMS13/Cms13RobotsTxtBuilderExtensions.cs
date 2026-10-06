using DavidHome.Optimizely.VirtualText.Contracts;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.DependencyInjection;

public static class Cms13RobotsTxtBuilderExtensions
{
    public static IVirtualTextBuilder AddRobotsTxtCms13Extension(this IVirtualTextBuilder builder, IConfiguration configuration) =>
        builder.AddRobotsTxtExtension(configuration);
}
