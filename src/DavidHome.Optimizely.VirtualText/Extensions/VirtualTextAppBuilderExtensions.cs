using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Core.Controllers;

// ReSharper disable CheckNamespace

namespace Microsoft.AspNetCore.Builder;

public static class VirtualTextAppBuilderExtensions
{
    extension(IApplicationBuilder app)
    {
        /// <summary>
        /// Registers Virtual Text functionality in the application.
        /// </summary>
        /// <returns></returns>
        public IVirtualTextAppBuilder UseDavidHomeVirtualText()
        {
            return app.UseDavidHomeVirtualTextCore();
        }
    }
}