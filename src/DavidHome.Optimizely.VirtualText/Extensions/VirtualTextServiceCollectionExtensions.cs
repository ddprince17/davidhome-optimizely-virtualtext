using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Models;
using DavidHome.Optimizely.VirtualText.Controllers;
using DavidHome.Optimizely.VirtualText.UI;
using Microsoft.Extensions.Configuration;

// ReSharper disable CheckNamespace

namespace Microsoft.Extensions.DependencyInjection;

public static class VirtualTextServiceCollectionExtensions
{

    extension(IServiceCollection services)
    {
        public IVirtualTextBuilder AddDavidHomeVirtualText(IConfiguration configuration)
        {
            var configSection = configuration
                .GetSection(nameof(DavidHome))
                .GetSection(nameof(DavidHome.Optimizely.VirtualText));
            
            return services
                .Configure<VirtualTextOptions>(configSection)
                .Configure<VirtualTextUiOptions>(options =>
                {
                    if (!options.Modules.Contains(typeof(DefaultController)))
                    {
                        options.Modules.Add(typeof(DefaultController));
                    }
                })
                .AddDavidHomeVirtualTextCore();
        }
    }
}