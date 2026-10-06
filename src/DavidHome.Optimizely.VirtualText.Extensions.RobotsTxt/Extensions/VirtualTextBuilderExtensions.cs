using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Models;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Controllers;
using DavidHome.Optimizely.VirtualText.UI;
using Microsoft.Extensions.Configuration;

// ReSharper disable CheckNamespace

namespace Microsoft.Extensions.DependencyInjection;

public static class VirtualTextBuilderExtensions
{
    
    extension(IVirtualTextBuilder serviceBuilder)
    {
        public IVirtualTextBuilder AddRobotsTxtExtension(IConfiguration configuration)
        {
            var configSection = configuration
                .GetSection(nameof(DavidHome))
                .GetSection(nameof(DavidHome.Optimizely.VirtualText));
            
            serviceBuilder.Services
                .Configure<RobotsTxtVirtualTextOptions>(configSection)
                .Configure<VirtualTextUiOptions>(options =>
                {
                    if (!options.Modules.Contains(typeof(RobotsAdminController)))
                    {
                        options.Modules.Add(typeof(RobotsAdminController));
                    }
                });

            return serviceBuilder.AddRobotsTxtCore();
        }
    }
}
