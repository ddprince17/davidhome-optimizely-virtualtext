using System.Reflection;
using System.Security.Claims;
using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Core.Services;
using DavidHome.Optimizely.VirtualText.Integration;
using DavidHome.Optimizely.VirtualText.Models;
using DavidHome.Optimizely.VirtualText.Plugin;
using DavidHome.Optimizely.VirtualText.Routing;
using DavidHome.Optimizely.VirtualText.UI;
using DavidHome.Optimizely.VirtualText.Controllers;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Controllers;
using EPiServer.Core;
using EPiServer.Core.Routing;
using EPiServer.Core.Routing.Pipeline;
using EPiServer.Core.Routing.Pipeline.Internal;
using EPiServer.DataAbstraction;
using EPiServer.Framework;
using EPiServer.Framework.Initialization;
using EPiServer.Framework.TypeScanner;
using EPiServer.Framework.Web;
using EPiServer.Web.Routing;
using EPiServer.Shell.Modules;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
#if CMS12
using EPiServer.Web;
#else
using EPiServer.Applications;
#endif

namespace DavidHome.Optimizely.VirtualText.Tests;

[TestClass]
public class VirtualTextTests
{
    [TestMethod]
    [DataRow("EXAMPLE.com", "exact")]
    [DataRow("other.com", "wildcard")]
    [DataRow(null, "site-default")]
    public async Task FileSelectionUsesExactHostThenWildcardThenSiteDefault(string? host, string expected)
    {
        var locations = Substitute.For<IVirtualFileLocationService>();
        locations.QueryFileLocationsAsync(Arg.Any<VirtualFileLocationQuery>(), Arg.Any<CancellationToken>()).Returns(new PagedResult<VirtualFileLocation>
        {
            HasMore = false,
            Items = [Location("global", null, null), Location("site-default", "editorial", null),
                Location("wildcard", "editorial", "*"), Location("exact", "EDITORIAL", "example.com"), Location("other-site", "commerce", "example.com")]
        });
        var data = await new VirtualTextFileResolver(locations).ResolveAsync("robots.txt", "editorial", host);
        Assert.AreEqual(expected, data!.FileLocation!.VirtualPath);
        Assert.AreEqual("editorial", data.SiteId);
    }

    [TestMethod]
    public async Task MissingSiteSpecificFileFallsBackToTheGlobalFile()
    {
        var locations = Substitute.For<IVirtualFileLocationService>();
        locations.QueryFileLocationsAsync(Arg.Any<VirtualFileLocationQuery>(), Arg.Any<CancellationToken>()).Returns(new PagedResult<VirtualFileLocation>
        { HasMore = false, Items = [Location("other-site", "commerce", null), Location("global", null, null)] });
        var data = await new VirtualTextFileResolver(locations).ResolveAsync("robots.txt", "editorial", "example.com");
        Assert.AreEqual("global", data!.FileLocation!.VirtualPath);
    }

    [TestMethod]
    public void SiteInformationKeepsTheNativeIdentityAndHosts()
    {
        using var fixture = new Fixture();
        var service = fixture.Provider.GetRequiredService<VirtualTextCmsSiteService>();
        var site = service.List().Single();
        Assert.AreEqual(fixture.SiteId, site.Id);
        Assert.AreEqual("Editorial", site.Name);
        CollectionAssert.AreEqual(new[] { "example.com" }, site.Hosts.ToArray());
        var selected = service.Get(site.Id)!;
        Assert.AreEqual(site.Id, selected.Id);
        Assert.AreEqual(site.Name, selected.Name);
        CollectionAssert.AreEqual(site.Hosts.ToArray(), selected.Hosts.ToArray());
        var reference = new ContentReference(9, 4, "external");
        service.GetIdByContent(reference);
        fixture.Resolver.Received().GetByContent(reference, false);
    }

    [TestMethod]
    public void NativeRouterUsesTheCurrentStartPageAndDisposesItsAsyncScope()
    {
        using var fixture = new Fixture();
        var router = new VirtualTextPartialRouter(fixture.Provider.GetRequiredService<IServiceScopeFactory>(), fixture.Http);
        var old = Substitute.For<IContent>();
        old.ContentLink.Returns(new ContentReference(7, 3));
        var request = Incoming("robots.txt");
        var data = (VirtualTextRoutedData)router.RoutePartial(old, request)!;
        Assert.AreEqual(fixture.SiteId, data.SiteId);
        Assert.AreEqual("", request.RemainingSegments.ToString());
        Assert.IsTrue(fixture.LastLocations!.Disposed);
        Assert.AreEqual(fixture.Token, fixture.LastLocations.Cancellation);
        fixture.ChangeStartPage(10);
        var rejected = Incoming("robots.txt");
        Assert.IsNull(router.RoutePartial(old, rejected));
        Assert.AreEqual("robots.txt", rejected.RemainingSegments.ToString());
        var current = Substitute.For<IContent>();
        current.ContentLink.Returns(new ContentReference(10));
        Assert.IsNotNull(router.RoutePartial(current, Incoming("robots.txt")));
        var outgoing = router.GetPartialVirtualPath(new VirtualTextRoutedData { SiteId = fixture.SiteId, FileLocation = Location("robots.txt", fixture.SiteId, null) }, new UrlGeneratorContext(current.ContentLink));
        Assert.AreEqual(10, outgoing!.BasePathRoot.ID);
    }

    [TestMethod]
    public void MissingFilesDoNotConsumeTheNativeRoute()
    {
        using var fixture = new Fixture { Found = false };
        var router = new VirtualTextPartialRouter(fixture.Provider.GetRequiredService<IServiceScopeFactory>(), fixture.Http);
        var page = Substitute.For<IContent>();
        page.ContentLink.Returns(new ContentReference(7));
        var request = Incoming("missing.txt");
        Assert.IsNull(router.RoutePartial(page, request));
        Assert.AreEqual("missing.txt", request.RemainingSegments.ToString());
    }

    [TestMethod]
    public void RoutingPipelineArgumentsMatchTheNativeCmsConstructors()
    {
        foreach (var step in VirtualTextRoutingPipeline.Create())
        {
            Assert.IsNotNull(ActivatorUtilities.CreateFactory(step.Type, step.CustomArguments?.Select(value => value.GetType()).ToArray() ?? []));
        }
    }

    [TestMethod]
    public void ModuleRoutesUseTheSharedControllerAssembly()
    {
        var module = Substitute.For<IVirtualTextModuleService>();
        module.GetResourcePath(typeof(DefaultController), "{controller}/{action}/{id?}").Returns("/EPiServer/VirtualText/{controller}/{action}/{id?}");
        var application = new ApplicationModel();
        var controller = new ControllerModel(typeof(DefaultController).GetTypeInfo(), [new ModuleRouteAttribute(typeof(DefaultController))]);
        controller.Selectors.Add(new SelectorModel());
        application.Controllers.Add(controller);
        new VirtualTextModuleRouteConvention(module).Apply(application);
        Assert.AreEqual("/EPiServer/VirtualText/{controller}/{action}/{id?}", controller.Selectors.Single().AttributeRouteModel!.Template);
    }

    [TestMethod]
    [DataRow(false, false, typeof(ChallengeResult))]
    [DataRow(true, false, typeof(ForbidResult))]
    [DataRow(true, true, null)]
    public void PermissionChecksAllowEitherConfiguredPermission(bool authenticated, bool granted, Type? expected)
    {
        var permissions = Substitute.For<IVirtualTextPermissionService>();
        var user = new ClaimsPrincipal(new ClaimsIdentity([], authenticated ? "test" : null));
        permissions.IsPermitted(user, PluginPermissions.GroupName, PluginPermissions.EditPermissionsName).Returns(granted);
        using var provider = new ServiceCollection().AddSingleton(permissions).BuildServiceProvider();
        var http = new DefaultHttpContext { User = user, RequestServices = provider };
        var context = new AuthorizationFilterContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), []);
        new AnyAuthorizePermissionAttribute(PluginPermissions.GroupName, PluginPermissions.ViewPermissionsName, PluginPermissions.EditPermissionsName).OnAuthorization(context);
        Assert.AreEqual(expected, context.Result?.GetType());
    }

    [TestMethod]
    [DataRow(true, false, "epi-pn-navigation--fixed-adjust")]
    [DataRow(true, true, "epi-pn-navigation--fullscreen-fixed-adjust")]
    [DataRow(false, true, null)]
    public async Task ShellWrapperAppliesNavigationOptionsAndPreservesPageContent(bool navigation, bool fullscreen, string? expectedClass)
    {
        var context = new TagHelperContext([], new Dictionary<object, object>(), "wrapper");
        var output = new TagHelperOutput("virtualtext-platform-navigation-wrapper", [], (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent().SetContent("content")));
        output.Content.SetContent("page content");
        var helper = new VirtualTextNavigationWrapperTagHelper(new VirtualTextCmsShellService())
        {
            ViewContext = new ViewContext { HttpContext = new DefaultHttpContext() },
            RenderNavigation = navigation, Fullscreen = fullscreen, Style = "width: 100%"
        };
        await helper.ProcessAsync(context, output);
        Assert.AreEqual(navigation ? "div" : null, output.TagName);
        Assert.AreEqual(expectedClass, output.Attributes["class"]?.Value);
        Assert.AreEqual("page content", output.Content.GetContent());
        if (navigation)
        {
            Assert.AreEqual("width: 100%", output.Attributes["style"].Value);
        }
    }

#if CMS12
    [TestMethod]
    [DataRow(VirtualTextShellComponent.Resources)]
    [DataRow(VirtualTextShellComponent.CommonSettings)]
    public async Task Cms12ShellReliesOnTheNativeNavigationHelperForResources(VirtualTextShellComponent component)
    {
        var context = new TagHelperContext([], new Dictionary<object, object>(), "shell");
        var output = new TagHelperOutput("virtualtext-resources", [], (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        await new VirtualTextCmsShellService().ProcessAsync(component, new DefaultHttpContext(), context, output, new());
        Assert.IsNull(output.TagName);
        Assert.IsTrue(output.Content.IsEmptyOrWhiteSpace);
    }
#endif

    [TestMethod]
    public void CmsRegistrationIncludesBothEnabledUiModules()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();
#if CMS12
        services.AddDavidHomeVirtualTextCms12(configuration).AddRobotsTxtCms12Extension(configuration);
#else
        services.AddDavidHomeVirtualTextCms13(configuration).AddRobotsTxtCms13Extension(configuration);
#endif
        using var provider = services.BuildServiceProvider();
        var modules = provider.GetRequiredService<IOptions<ProtectedModuleOptions>>().Value.Items.Select(module => module.Name).ToArray();
        CollectionAssert.Contains(modules, typeof(DefaultController).Assembly.GetName().Name!);
        CollectionAssert.Contains(modules, typeof(RobotsAdminController).Assembly.GetName().Name!);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void InitializationRestoresCompiledViewsAndRegistersNativeRoutingOnce(bool waitForCms)
    {
        var services = new ServiceCollection();
        var parts = new ApplicationPartManager();
        var templates = Substitute.For<ITemplateRepository>();
#if CMS12
        var routes = new PartialRouteHandler(new EPiServer.Framework.TypeScanner.TypeRelater(), []);
        var engine = new InitializationEngine(Array.Empty<IInitializableModule>(), HostType.TestFramework);
#else
        var routes = new PartialRouteHandler([]);
        var engine = new InitializationEngine(services, Substitute.For<ITypeScannerLookup>());
#endif
        var pipelines = new UrlResolverPipelineRegistry([], new RoutingOptions());
        services.AddSingleton(parts).AddSingleton(templates).AddSingleton(routes).AddSingleton(pipelines);
        services.AddHttpContextAccessor();
        services.AddSingleton<VirtualTextPartialRouter>();
        if (waitForCms)
        {
            services.AddSingleton(engine);
        }

        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        var options = new VirtualTextUiOptions();
        options.Modules.Add(typeof(DefaultController));
        options.Modules.Add(typeof(RobotsAdminController));
        var integration = new VirtualTextCmsIntegration(provider, Options.Create(options));
        integration.Initialize();
        if (waitForCms)
        {
            templates.DidNotReceiveWithAnyArgs().AddTemplates(default!, default!);
            engine.OnInitComplete();
        }
        integration.Initialize();
        Assert.AreEqual(1, pipelines.All.Count(pipeline => pipeline.Name == "VirtualTextRoute"));
        Assert.AreEqual(1, routes.GetIncomingRouters(typeof(PageData)).Count());
        foreach (var type in new[] { typeof(DefaultController), typeof(RobotsAdminController), typeof(VirtualTextCmsController) })
        {
            Assert.AreEqual(1, parts.ApplicationParts.OfType<AssemblyPart>().Count(part => part.Assembly == type.Assembly));
        }

        Assert.IsTrue(parts.ApplicationParts.OfType<CompiledRazorAssemblyPart>().Any());
        templates.Received(1).AddTemplates(typeof(VirtualTextRoutedData), Arg.Is<TemplateModel[]>(models =>
            models.Length == 1 && models[0].TemplateType == typeof(VirtualTextCmsController) && models[0].AvailableWithoutTag));
    }

    [TestMethod]
    public void SharedCoreContractsAndUiHaveNoEpiServerAssemblyReferences()
    {
        foreach (var assembly in new[] { typeof(IVirtualFileLocationService).Assembly, typeof(VirtualTextFileResolver).Assembly,
            typeof(VirtualTextRoutedData).Assembly, typeof(DefaultController).Assembly, typeof(RobotsAdminController).Assembly })
        {
            Assert.IsFalse(assembly.GetReferencedAssemblies().Any(reference => reference.Name!.StartsWith("EPiServer", StringComparison.Ordinal)));
        }
    }

    private static VirtualFileLocation Location(string path, string? site, string? host) => new() { VirtualPath = path, SiteId = site, HostName = host };
    private static UrlResolverContext Incoming(string path) => new(new Uri("https://example.com/" + path)) { RemainingSegments = path.AsMemory() };

    private sealed class Fixture : IDisposable
    {
        public HttpContextAccessor Http { get; } = new() { HttpContext = new DefaultHttpContext() };
        private readonly CancellationTokenSource _cancellation = new();
        public CancellationToken Token => _cancellation.Token;
        public bool Found { get; set; } = true;
        public Locations? LastLocations { get; private set; }
        public ServiceProvider Provider { get; }
#if CMS12
        public SiteDefinition Site { get; } = new() { Id = Guid.Parse("d7413fde-7fd1-4560-b880-034515b7781c"), Name = "Editorial", StartPage = new(7) };
        public ISiteDefinitionResolver Resolver { get; } = Substitute.For<ISiteDefinitionResolver>();
        public string SiteId => Site.Id.ToString("N");
#else
        public InProcessWebsite Site { get; } = new("editorial", new(7)) { DisplayName = "Editorial" };
        public IApplicationResolver Resolver { get; } = Substitute.For<IApplicationResolver>();
        public string SiteId => Site.Name;
#endif
        public Fixture()
        {
            var services = new ServiceCollection();
#if CMS12
            var repository = Substitute.For<ISiteDefinitionRepository>();
            Site.Hosts.Add(new HostDefinition { Name = "example.com" });
            repository.Get(Site.Id).Returns(Site);
#else
            var repository = Substitute.For<IApplicationRepository>();
            Site.Hosts.Add(new ApplicationHost("example.com"));
            repository.Get(Site.Name).Returns(Site);
#endif
            repository.List().Returns([Site]);
            Resolver.GetByContent(Arg.Any<ContentReference>(), false).Returns(Site);
            services.AddSingleton(repository).AddSingleton(Resolver).AddTransient<VirtualTextCmsSiteService>();
            services.AddScoped<IVirtualFileLocationService>(_ => LastLocations = new Locations(SiteId, Found));
            services.AddTransient<VirtualTextFileResolver>();
            Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
            Http.HttpContext!.Request.Host = new HostString("example.com");
            Http.HttpContext.RequestAborted = Token;
        }
        public void ChangeStartPage(int id)
        {
#if CMS12
            Site.StartPage = new(id);
#else
            Site.EntryPoint = new(id);
#endif
        }
        public void Dispose()
        {
            Provider.Dispose();
            _cancellation.Dispose();
            Http.HttpContext = null;
        }
    }

    private sealed class Locations(string siteId, bool found) : IVirtualFileLocationService, IAsyncDisposable
    {
        public bool Disposed { get; private set; }
        public CancellationToken Cancellation { get; private set; }
        public Task<PagedResult<VirtualFileLocation>> QueryFileLocationsAsync(VirtualFileLocationQuery query, CancellationToken cancellationToken = default)
        {
            Cancellation = cancellationToken;
            return Task.FromResult(new PagedResult<VirtualFileLocation> { HasMore = false, Items = found ? [Location("robots.txt", siteId, "example.com")] : [] });
        }
        public Task<PagedResult<VirtualFileLocation>> QueryFileLocationsFuzzyAsync(VirtualFileLocationQuery query, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task UpsertFileLocationAsync(VirtualFileLocation location, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public Task DeleteFileLocationAsync(string virtualPath, string? siteId = null, string? hostName = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }
}
