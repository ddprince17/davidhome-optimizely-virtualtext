using DavidHome.Optimizely.VirtualText.TestWebsite.Business;
using DavidHome.Optimizely.VirtualText.TestWebsite.Extensions;
#if NET8_0
using EPiServer.Cms.Shell;
#else
using EPiServer.Cms.UI.VisitorGroups;
#endif
using EPiServer.Cms.UI.AspNetIdentity;
using EPiServer.Data;
using EPiServer.DependencyInjection;
using EPiServer.Scheduler;
using EPiServer.Web.Routing;
using Microsoft.AspNetCore.DataProtection;

namespace DavidHome.Optimizely.VirtualText.TestWebsite;

public class Startup
{
    private readonly IWebHostEnvironment _webHostingEnvironment;
    private readonly IConfiguration _configuration;

    public Startup(IWebHostEnvironment webHostingEnvironment, IConfiguration configuration)
    {
        _webHostingEnvironment = webHostingEnvironment;
        _configuration = configuration;
    }

    public void ConfigureServices(IServiceCollection services)
    {
        if (_webHostingEnvironment.IsDevelopment() || _webHostingEnvironment.IsEnvironment(BrowserFixture.EnvironmentName))
        {
            AppDomain.CurrentDomain.SetData("DataDirectory", Path.Combine(_webHostingEnvironment.ContentRootPath, "App_Data"));

            services.Configure<SchedulerOptions>(options => options.Enabled = false);
        }

        if (_webHostingEnvironment.IsEnvironment(BrowserFixture.EnvironmentName))
        {
            services.AddDataProtection().PersistKeysToFileSystem(
                new DirectoryInfo(Path.Combine(_webHostingEnvironment.ContentRootPath, "App_Data", "keys")));
        }

        services
            .Configure<DataAccessOptions>(options =>
            {
#if !NET8_0
                options.UpdateDatabaseCompatibilityLevel = true;
#endif
                if (_webHostingEnvironment.IsEnvironment(BrowserFixture.EnvironmentName))
                {
                    options.CreateDatabaseSchema = true;
                    options.UpdateDatabaseSchema = true;
                }
            })
            .AddCmsAspNetIdentity<ApplicationUser>()
            .AddCms()
            .AddAlloy()
#if NET8_0
            .AddDavidHomeVirtualTextCms12(_configuration)
#else
            .AddDavidHomeVirtualTextCms13(_configuration)
#endif
            .AddAzureTableLocation(_configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))
            .AddAzureBlobContent(_configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))
#if NET8_0
            .AddRobotsTxtCms12Extension(_configuration)
#else
            .AddRobotsTxtCms13Extension(_configuration)
#endif
            .AddAzureTableRobotsTxtStorage(_configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs")).Services
            .AddEmbeddedLocalization<Startup>();
#if !NET8_0
        services.AddVisitorGroupsMvc();
        services.AddVisitorGroupsUI();
#endif
        if (!_webHostingEnvironment.IsEnvironment(BrowserFixture.EnvironmentName))
        {
            services.AddAdminUserRegistration();
        }
        services.AddTransient<AlloySite>();

        // Required by Wangkanai.Detection
        services.AddDetection();

        services.AddSession(options =>
        {
            options.IdleTimeout = TimeSpan.FromSeconds(10);
            options.Cookie.HttpOnly = true;
            options.Cookie.IsEssential = true;
        });
    }

    public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
    {
        app.UseDavidHomeVirtualText()
            .UseAzureTableFileLocation()
            .UseAzureBlobFileStorage()
            .UseRobotsTxtExtension()
            .UseAzureTableRobotsTxtStorage();

        if (env.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }

        // Required by Wangkanai.Detection
        app.UseDetection();
        app.UseSession();

        app.UseStaticFiles();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();

        app.UseEndpoints(endpoints =>
        {
            endpoints.MapControllers();
            endpoints.MapContent();
        });
    }
}
