using System.Globalization;
using System.Text;
using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Integration;
using DavidHome.Optimizely.VirtualText.TestWebsite.Models.Pages;
using EPiServer.Cms.UI.AspNetIdentity;
using EPiServer.DataAccess;
using EPiServer.Security;
using EPiServer.Web;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Identity;
#if !NET8_0
using EPiServer.Applications;
#endif

namespace DavidHome.Optimizely.VirtualText.TestWebsite;

internal static class BrowserFixture
{
    public const string EnvironmentName = "BrowserTests";

    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var addresses = provider.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        var url = new Uri(addresses.Addresses.Single());
        if (!url.IsLoopback)
        {
            throw new InvalidOperationException("The browser fixture requires a loopback host.");
        }

        var password = provider.GetRequiredService<IConfiguration>()["BrowserTests:Password"]
            ?? throw new InvalidOperationException("Supply a per-run browser account password.");
        var roles = provider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = provider.GetRequiredService<ApplicationUserManager<ApplicationUser>>();
        foreach (var (name, role) in new[] { ("editor", "VirtualTextEditors"), ("reader", "VirtualTextReaders") })
        {
            Check(await roles.CreateAsync(new IdentityRole(role)));
            var user = new ApplicationUser { UserName = name, Email = $"{name}@alloy.test", EmailConfirmed = true, IsApproved = true };
            Check(await users.CreateAsync(user, password));
            Check(await users.AddToRoleAsync(user, role));
        }

        var permissions = provider.GetRequiredService<PermissionRepository>();
        await permissions.SavePermissionsAsync(VirtualTextCmsPermissions.ViewSettings, [new SecurityEntity("VirtualTextReaders", SecurityEntityType.Role)]);
        await permissions.SavePermissionsAsync(VirtualTextCmsPermissions.EditSettings, [new SecurityEntity("VirtualTextEditors", SecurityEntityType.Role)]);

        var content = provider.GetRequiredService<IContentRepository>();
        var language = CultureInfo.GetCultureInfo("en");
        var start = content.GetDefault<StartPage>(provider.GetRequiredService<SystemDefinition>().RootPage, language);
        start.Name = "Alloy Browser Site";
        start.SiteLogotype.Title = "Alloy";
        var startLink = content.Save(start, SaveAction.Publish, AccessLevel.NoAccess);
        var about = content.GetDefault<StandardPage>(startLink, language);
        about.Name = "About Alloy";
        about.URLSegment = "about-alloy";
        about.MainBody = new XhtmlString("<p>Published by the Alloy browser fixture.</p>");
        content.Save(about, SaveAction.Publish, AccessLevel.NoAccess);

#if NET8_0
        provider.GetRequiredService<ISiteDefinitionRepository>().Save(new SiteDefinition
        {
            Id = Guid.Parse("d430e857-8001-43f3-b4ac-02cc40316c2e"),
            Name = "Alloy Browser Site", StartPage = startLink, SiteUrl = url,
            Hosts = [new HostDefinition { Name = url.Authority, Type = HostDefinitionType.Primary }]
        });
#else
        await provider.GetRequiredService<IApplicationRepository>().SaveAsync(new Website("AlloyBrowser", startLink)
        {
            DisplayName = "Alloy Browser Site",
            Hosts = { new ApplicationHost(url.Authority) { Type = ApplicationHostType.Primary, PreferredUrlScheme = UrlScheme.Http } }
        });
#endif
        var files = provider.GetRequiredService<IVirtualFileContentService>();
        using var import = new MemoryStream(Encoding.UTF8.GetBytes("Alloy import fixture"));
        await files.SaveVirtualFileContentAsync("import-me.txt", null, null, import);
        using var robots = new MemoryStream(Encoding.UTF8.GetBytes("User-agent: *\nAllow: /\n"));
        await files.SaveVirtualFileContentAsync("robots.txt", null, null, robots);
        await provider.GetRequiredService<IVirtualFileBridgeService>().MoveAndUpsertLocationAsync("robots.txt", null, null, null, null);
        Console.WriteLine($"Alloy browser fixture ready at {url} (.NET {Environment.Version}, CMS {typeof(IContentRepository).Assembly.GetName().Version})");
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join(", ", result.Errors.Select(error => error.Description)));
        }
    }
}
