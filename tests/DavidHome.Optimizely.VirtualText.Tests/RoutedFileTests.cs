using System.Text;
using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Core.Services;
using DavidHome.Optimizely.VirtualText.Integration;
using DavidHome.Optimizely.VirtualText.Models;
using EPiServer.Core;
using EPiServer.Web.Routing;
using EPiServer.Web.Routing.Matching;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace DavidHome.Optimizely.VirtualText.Tests;

[TestClass]
public class RoutedFileTests
{
    [TestMethod]
    [DataRow("NEWS.EXAMPLE", "news.example")]
    [DataRow("other.example", "*")]
    [DataRow(null, null)]
    public async Task ResolverChoosesTheBestHostAcrossStoragePages(string? requestHost, string? expectedHost)
    {
        const string path = "ads.txt";
        using var cancellation = new CancellationTokenSource();
        var locations = Substitute.For<IVirtualFileLocationService>();
        locations.QueryFileLocationsAsync(Arg.Is<VirtualFileLocationQuery>(q => q.VirtualPaths!.Single() == path), cancellation.Token)
            .Returns(call => call.Arg<VirtualFileLocationQuery>().PageNumber switch
            {
                1 => new PagedResult<VirtualFileLocation>
                {
                    Items = [new() { VirtualPath = path }, new() { VirtualPath = path, SiteId = "news" }], HasMore = true
                },
                2 => new PagedResult<VirtualFileLocation>
                {
                    Items = [new() { VirtualPath = path, SiteId = "other", HostName = "news.example" },
                        new() { VirtualPath = path, SiteId = "news", HostName = "*" }], HasMore = true
                },
                3 => new PagedResult<VirtualFileLocation>
                {
                    Items = [new() { VirtualPath = path, SiteId = "news", HostName = "news.example" }], HasMore = false
                },
                _ => throw new AssertFailedException("Unexpected storage page.")
            });

        var route = await new VirtualTextFileResolver(locations).ResolveAsync(path, "news", requestHost, cancellation.Token);

        Assert.IsNotNull(route?.FileLocation);
        Assert.AreEqual("news", route.FileLocation.SiteId);
        Assert.AreEqual(expectedHost, route.FileLocation.HostName);
    }

    [TestMethod]
    [DataRow("Staging", "ROBOTS.TXT", false, "custom policy", "custom policy")]
    [DataRow("Staging", "robots.txt", false, "", "User-agent: *\nDisallow: /\n")]
    [DataRow("Production", "robots.txt", false, "custom policy", "stored text")]
    [DataRow("Staging", "robots.txt", true, "custom policy", "stored text")]
    [DataRow("Staging", "ads.txt", false, "custom policy", "stored text")]
    public async Task CmsRoutedFileAppliesTheConfiguredRobotsTransform(string environment, string path, bool disabled,
        string replacement, string expected)
    {
        using var cancellation = new CancellationTokenSource();
        var content = Substitute.For<IVirtualFileContentService>();
        using var original = new MemoryStream(Encoding.UTF8.GetBytes("stored text")) { Position = 3 };
        content.GetVirtualFileContentAsync(path, null, null, cancellation.Token).Returns(original);
        using var services = Services(content, environment, disabled, replacement);
        using var controller = ActivatorUtilities.CreateInstance<VirtualTextCmsController>(services);
        // A global fallback still has a requesting site, but uses the global storage key.
        controller.ControllerContext = RoutedContext(new VirtualTextRoutedData
        {
            SiteId = "news", FileLocation = new VirtualFileLocation { VirtualPath = path }
        }, cancellation.Token);

        var result = (FileStreamResult)await controller.Index();
        using var reader = new StreamReader(result.FileStream);

        Assert.AreEqual("text/plain", result.ContentType);
        Assert.AreEqual(expected, await reader.ReadToEndAsync());
        Assert.AreEqual(ReferenceEquals(original, result.FileStream), original.CanRead);
        await content.Received(1).GetVirtualFileContentAsync(path, null, null, cancellation.Token);
    }

    [TestMethod]
    public async Task CmsRoutedFileReturnsNotFoundForUnrelatedIncompleteOrMissingContent()
    {
        var content = Substitute.For<IVirtualFileContentService>();
        using var services = Services(content, "Production", false, "");
        using var controller = ActivatorUtilities.CreateInstance<VirtualTextCmsController>(services);
        controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() };
        Assert.IsInstanceOfType<NotFoundResult>(await controller.Index());
        foreach (var partial in new object[] { "unrelated", new VirtualTextRoutedData { SiteId = "news" },
                     new VirtualTextRoutedData { FileLocation = new() { VirtualPath = "ads.txt" } } })
        {
            controller.ControllerContext = RoutedContext(partial);
            Assert.IsInstanceOfType<NotFoundResult>(await controller.Index());
        }
        Assert.IsFalse(content.ReceivedCalls().Any());

        content.GetVirtualFileContentAsync("missing.txt", "news", "news.example").Returns((Stream?)null);
        controller.ControllerContext = RoutedContext(new VirtualTextRoutedData
        {
            SiteId = "news", FileLocation = new() { VirtualPath = "missing.txt", SiteId = "news", HostName = "news.example" }
        });
        Assert.IsInstanceOfType<NotFoundResult>(await controller.Index());
        await content.Received(1).GetVirtualFileContentAsync("missing.txt", "news", "news.example");
    }

    private static ServiceProvider Services(IVirtualFileContentService content, string environment, bool disabled, string replacement)
    {
        var web = Substitute.For<IWebHostEnvironment>();
        web.EnvironmentName.Returns(environment);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DavidHome:VirtualText:RobotsTxt:DisableRobotsTxtManipulator"] = disabled.ToString(),
            ["DavidHome:VirtualText:RobotsTxt:DefaultManipulatorContent"] = replacement
        }).Build();
        var services = new ServiceCollection().AddSingleton(content).AddSingleton(web);
#if CMS12
        services.AddDavidHomeVirtualTextCms12(configuration).AddRobotsTxtCms12Extension(configuration);
#else
        services.AddDavidHomeVirtualTextCms13(configuration).AddRobotsTxtCms13Extension(configuration);
#endif
        return services.BuildServiceProvider();
    }

    private static ControllerContext RoutedContext(object partial, CancellationToken cancellation = default)
    {
        var http = new DefaultHttpContext { RequestAborted = cancellation };
        var feature = Substitute.For<IContentRouteFeature>();
        var page = Substitute.For<IContent>();
#if CMS12
        feature.RoutedContentData.Returns(new ContentRouteData(page, "en", "", partial, new EPiServer.Web.HostDefinition()));
#else
        feature.RoutedContentData.Returns(new ContentRouteData(page, "en", "", partial,
            new EPiServer.Applications.InProcessWebsite("news", new(7)), new EPiServer.Applications.ApplicationHost("news.example"), []));
#endif
        http.Features.Set(feature);
        return new ControllerContext { HttpContext = http };
    }
}
