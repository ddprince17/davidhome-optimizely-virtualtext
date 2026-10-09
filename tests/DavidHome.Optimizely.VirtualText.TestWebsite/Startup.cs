using DavidHome.Optimizely.VirtualText.TestWebsite.Extensions;
using EPiServer.Cms.UI.AspNetIdentity;
using EPiServer.Data;
using EPiServer.DependencyInjection;
using EPiServer.Scheduler;
using EPiServer.Web.Routing;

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
        if (_webHostingEnvironment.IsDevelopment())
        {
            AppDomain.CurrentDomain.SetData("DataDirectory", Path.Combine(_webHostingEnvironment.ContentRootPath, "App_Data"));

            services.Configure<SchedulerOptions>(options => options.Enabled = false);
        }

        services
            .Configure<DataAccessOptions>(options =>
            {
                options.UpdateDatabaseCompatibilityLevel = true;
            })
            .AddCmsAspNetIdentity<ApplicationUser>()
            .AddCms()
            .AddAlloy()
            .AddDavidHomeVirtualTextCms13(_configuration)
            .AddAzureTableLocation(_configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))
            .AddAzureBlobContent(_configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))
            .AddRobotsTxtCms13Extension(_configuration)
            .AddAzureTableRobotsTxtStorage(_configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs")).Services
            .AddAdminUserRegistration()
            .AddEmbeddedLocalization<Startup>()
            .AddVisitorGroupsMvc();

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
            endpoints.MapContent();
        });
    }
}
