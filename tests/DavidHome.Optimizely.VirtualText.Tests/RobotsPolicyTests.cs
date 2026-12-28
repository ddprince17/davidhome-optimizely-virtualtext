using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Contracts;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Controllers;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Middleware;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Models;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Services;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.TagHelpers;
using DavidHome.Optimizely.VirtualText.UI;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DavidHome.Optimizely.VirtualText.Tests;

[TestClass]
public class RobotsPolicyTests
{
    private readonly IHostEnvironment _environment = Substitute.For<IHostEnvironment>();
    private readonly RobotsIndexingPolicyService _policy;
    private readonly RobotsAdminController _admin;

    public RobotsPolicyTests()
    {
        _environment.EnvironmentName.Returns("Staging");
        _policy = new RobotsIndexingPolicyService(new SettingsStore(), _environment);
        _admin = new RobotsAdminController(_policy, Substitute.For<IVirtualTextPermissionService>(),
            Substitute.For<IOptionsMonitor<RobotsTxtVirtualTextOptions>>())
        {
            TempData = new TempDataDictionary(new DefaultHttpContext(), Substitute.For<ITempDataProvider>())
        };
    }

    [TestMethod]
    [DataRow("pRODuction", null)]
    [DataRow("Staging", "noindex, nofollow")]
    [DataRow("Preview", "noindex, nofollow")]
    public async Task MissingPolicyDefaultsDependOnTheCurrentEnvironment(string name, string? expected)
    {
        _environment.EnvironmentName.Returns(name);
        Assert.AreEqual(expected, await _policy.GetRobotsDirectiveForCurrentEnvironmentAsync());
        var current = (await _policy.ListVisibleEnvironmentsAsync()).Single();
        Assert.AreEqual(name, current.EnvironmentName);
        Assert.AreEqual(expected, current.RobotsDirective);
        Assert.AreEqual(expected is null, current.AllowIndexing);
        Assert.IsTrue(current.IsCurrent);
        Assert.IsFalse(current.IsExplicit);
    }

    [TestMethod]
    public async Task SavingAnEmptyDirectiveAllowsStagingAndResetRestoresTheDefault()
    {
        await _policy.SaveEnvironmentSettingAsync("Production", "nofollow");
        await _policy.SaveEnvironmentSettingAsync("Development", "none");
        var save = await _admin.Save(new() { EnvironmentName = " staging ", RobotsDirectivePreset = "" }, default);

        Assert.AreEqual("Index", ((RedirectToActionResult)save).ActionName);
        Assert.IsNotNull(_admin.TempData["RobotsSuccess"]);
        Assert.IsNull(await _policy.GetRobotsDirectiveForCurrentEnvironmentAsync());
        var visible = await _policy.ListVisibleEnvironmentsAsync();
        CollectionAssert.AreEqual(new[] { "staging", "Development", "Production" }, visible.Select(row => row.EnvironmentName).ToArray());
        Assert.IsTrue(visible[0].IsCurrent && visible[0].IsExplicit && visible[0].AllowIndexing);
        Assert.IsFalse(visible.Skip(1).Any(row => row.IsCurrent));

        _admin.TempData.Clear();
        var reset = await _admin.Reset(" STAGING ", default);
        Assert.AreEqual("Index", ((RedirectToActionResult)reset).ActionName);
        Assert.IsNotNull(_admin.TempData["RobotsSuccess"]);
        Assert.AreEqual("noindex, nofollow", await _policy.GetRobotsDirectiveForCurrentEnvironmentAsync());
        var restored = (await _policy.ListVisibleEnvironmentsAsync()).First();
        Assert.IsFalse(restored.IsExplicit);
        Assert.IsFalse(restored.AllowIndexing);
    }

    [TestMethod]
    [DataRow(" ", "nofollow")]
    [DataRow("Staging", "max-image-preview: invalid")]
    [DataRow("Staging", "max-snippet: several")]
    [DataRow("Staging", "googlebot: unsupported")]
    public async Task InvalidSettingsReturnAnErrorAndPreserveThePreviousDirective(string name, string directive)
    {
        await _policy.SaveEnvironmentSettingAsync("Staging", "nosnippet");
        var result = await _admin.Save(new() { EnvironmentName = name, RobotsDirectivePreset = directive }, default);

        Assert.AreEqual("Index", ((RedirectToActionResult)result).ActionName);
        Assert.IsFalse(string.IsNullOrWhiteSpace(_admin.TempData["RobotsError"] as string));
        Assert.IsNull(_admin.TempData["RobotsSuccess"]);
        Assert.AreEqual("nosnippet", await _policy.GetRobotsDirectiveForCurrentEnvironmentAsync());
    }

    [TestMethod]
    [DataRow("NOINDEX, noindex, GoogleBot: NoFollow, max-image-preview: LARGE",
        "nosnippet, noindex, googlebot: nofollow, max-image-preview:large", "noindex, max-image-preview:large")]
    [DataRow("GoogleBot: noindex", "nosnippet, googlebot: noindex", "all")]
    [DataRow("", "nosnippet", "all")]
    public async Task ResponseHeaderIncludesCrawlerRulesAndMetaOnlyUsesGeneralDirectives(string directive,
        string expectedHeader, string expectedMeta)
    {
        await _policy.SaveEnvironmentSettingAsync("Staging", directive);
        var response = new StartingResponseFeature();
        var http = new DefaultHttpContext();
        http.Features.Set<IHttpResponseFeature>(response);
        await new RobotsNoIndexMiddleware(_policy).InvokeAsync(http, context =>
        {
            context.Response.Headers["X-Robots-Tag"] = "nosnippet";
            return Task.CompletedTask;
        });
        await response.StartAsync();
        Assert.AreEqual(expectedHeader, http.Response.Headers["X-Robots-Tag"].ToString());

        var meta = new TagHelperOutput("meta", [new("name", "robots"), new("content", "all")],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        await new RobotsMetaTagHelper(_policy) { Name = "robots" }.ProcessAsync(new TagHelperContext([], new Dictionary<object, object>(), "meta"), meta);
        Assert.AreEqual(expectedMeta, meta.Attributes["content"].Value);
    }

    private sealed class StartingResponseFeature : HttpResponseFeature
    {
        public Func<Task> StartAsync { get; private set; } = null!;
        public override void OnStarting(Func<object, Task> callback, object state) => StartAsync = () => callback(state);
    }

    private sealed class SettingsStore : IRobotsEnvironmentIndexingSettingsStore
    {
        private readonly Dictionary<string, RobotsEnvironmentIndexingSetting> _rows = new(StringComparer.OrdinalIgnoreCase);
        public Task<RobotsEnvironmentIndexingSetting?> GetAsync(string environmentName, CancellationToken cancellationToken = default)
            => Task.FromResult(_rows.GetValueOrDefault(environmentName));
        public IAsyncEnumerable<RobotsEnvironmentIndexingSetting> ListAsync(CancellationToken cancellationToken = default)
            => _rows.Values.ToAsyncEnumerable();
        public Task UpsertAsync(RobotsEnvironmentIndexingSetting setting, CancellationToken cancellationToken = default)
        {
            _rows[setting.EnvironmentName] = setting;
            return Task.CompletedTask;
        }
        public Task DeleteAsync(string environmentName, CancellationToken cancellationToken = default)
        {
            _rows.Remove(environmentName);
            return Task.CompletedTask;
        }
    }
}
