using System.Text.Json;
using System.Text.RegularExpressions;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Models;
using DavidHome.Optimizely.VirtualText.Models;
using DavidHome.Optimizely.VirtualText.Plugin;
using DavidHome.Optimizely.VirtualText.UI;
using NSubstitute;

namespace DavidHome.Optimizely.VirtualText.Tests;

[TestClass]
public class AdminUiTests
{
    private const string ViewPermission = PluginPermissions.ViewPermissionsName;
    private const string EditPermission = PluginPermissions.EditPermissionsName;

    [TestMethod]
    [DataRow(AdminUiFixture.Files + "/Index")]
    [DataRow(AdminUiFixture.Robots + "/Index")]
    public async Task AdminPagesChallengeAnonymousUsersAndForbidUsersWithoutEitherPermission(string path)
    {
        await using var app = new AdminUiFixture();
        Assert.AreEqual(401, (await app.RequestAsync(path)).StatusCode);
        Assert.AreEqual(403, (await app.RequestAsync(path, "unrelated")).StatusCode);
    }

    [TestMethod]
    [DataRow(ViewPermission, false)]
    [DataRow(EditPermission, true)]
    public async Task FilePagesRenderModuleLinksSitesAndPermissions(string permission, bool canEdit)
    {
        await using var app = new AdminUiFixture();
        app.Sites.List().Returns([new VirtualTextSite("news", "News & Arts", ["news.example", "", "NEWS.EXAMPLE"])]);
        app.Locations.QueryFileLocationsFuzzyAsync(Arg.Any<VirtualFileLocationQuery>(), Arg.Any<CancellationToken>())
            .Returns(new PagedResult<VirtualFileLocation>
            {
                Items = [new() { VirtualPath = "robots.txt", SiteId = "news" }, new() { VirtualPath = "ads.txt" }],
                HasMore = false
            });

        var index = await app.RequestAsync(AdminUiFixture.Files + "/Index", permission);
        Assert.AreEqual(200, index.StatusCode);
        StringAssert.Contains(index.Body, "<title>Text Editor</title>");
        StringAssert.Contains(index.Body, """<vt-app data-bootstrap-id="vt-bootstrap">""");
        StringAssert.Contains(index.Body, "/assets/DavidHome.Optimizely.VirtualText/virtualtext-app.js");
        var editor = Bootstrap(index.Body, "vt-bootstrap");
        Assert.AreEqual(canEdit, editor.GetProperty("canEdit").GetBoolean());
        Assert.IsFalse(string.IsNullOrWhiteSpace(editor.GetProperty("antiForgeryToken").GetString()));
        Assert.AreEqual("Default (All Sites)", editor.GetProperty("sites")[0].GetProperty("name").GetString());
        var site = editor.GetProperty("sites")[1];
        Assert.AreEqual("News & Arts", site.GetProperty("name").GetString());
        Assert.AreEqual("news.example", site.GetProperty("hosts").EnumerateArray().Single().GetString());
        var files = editor.GetProperty("files");
        Assert.AreEqual("ads.txt", files[0].GetProperty("virtualPath").GetString());
        Assert.IsTrue(files[0].GetProperty("isDefault").GetBoolean());
        Assert.AreEqual("News & Arts", files[1].GetProperty("siteName").GetString());
        foreach (var action in new[] { "FileContent", "FileList", "SaveFile", "CopyFile", "DeleteFile" })
        {
            var key = JsonNamingPolicy.CamelCase.ConvertName(action + "Url");
            Assert.AreEqual(AdminUiFixture.Files + "/" + action, editor.GetProperty("endpoints").GetProperty(key).GetString());
        }

        var import = await app.RequestAsync(AdminUiFixture.Files + "/Import", permission);
        Assert.AreEqual(200, import.StatusCode);
        StringAssert.Contains(import.Body, """<vt-import-app data-bootstrap-id="vt-import-bootstrap">""");
        var importer = Bootstrap(import.Body, "vt-import-bootstrap");
        Assert.AreEqual(canEdit, importer.GetProperty("canEdit").GetBoolean());
        Assert.AreEqual("news", importer.GetProperty("sites")[1].GetProperty("siteId").GetString());
        Assert.AreEqual(AdminUiFixture.Files + "/ImportList", importer.GetProperty("endpoints").GetProperty("importListUrl").GetString());
        Assert.AreEqual(AdminUiFixture.Files + "/ImportFile", importer.GetProperty("endpoints").GetProperty("importFileUrl").GetString());
    }

    [TestMethod]
    public async Task RobotsPageOnlyRendersEditableFormsForEditors()
    {
        await using var app = new AdminUiFixture();
        app.Policy.ListVisibleEnvironmentsAsync(Arg.Any<CancellationToken>()).Returns(
        [
            new RobotsEnvironmentPolicyViewModel { EnvironmentName = "Staging", IsCurrent = true, IsExplicit = true, RobotsDirective = "noindex" },
            new RobotsEnvironmentPolicyViewModel { EnvironmentName = "Production", AllowIndexing = true }
        ]);

        var viewer = await app.RequestAsync(AdminUiFixture.Robots + "/Index", ViewPermission);
        Assert.AreEqual(200, viewer.StatusCode);
        StringAssert.Contains(viewer.Body, "You do not have permission to edit settings.");
        Assert.IsFalse(viewer.Body.Contains("<form"));

        var editor = await app.RequestAsync(AdminUiFixture.Robots + "/Index", EditPermission);
        Assert.AreEqual(200, editor.StatusCode);
        StringAssert.Contains(editor.Body, "<title>Robots.txt Indexing</title>");
        StringAssert.Contains(editor.Body, "Current environment");
        StringAssert.Contains(editor.Body, "Indexing allowed");
        Assert.AreEqual(2, Regex.Matches(editor.Body, $"action=\"{Regex.Escape(AdminUiFixture.Robots)}/Save\"").Count);
        Assert.AreEqual(1, Regex.Matches(editor.Body, $"action=\"{Regex.Escape(AdminUiFixture.Robots)}/Reset\"").Count);
        StringAssert.Contains(editor.Body, """name="RobotsDirectivePreset" value="noindex" """);
    }

    [TestMethod]
    [DataRow(AdminUiFixture.Files + "/SaveFile")]
    [DataRow(AdminUiFixture.Files + "/CopyFile")]
    [DataRow(AdminUiFixture.Files + "/DeleteFile")]
    [DataRow(AdminUiFixture.Files + "/ImportFile")]
    [DataRow(AdminUiFixture.Robots + "/Save")]
    [DataRow(AdminUiFixture.Robots + "/Reset")]
    public async Task AdminMutationsRequireAuthenticationEditPermissionAndAntiforgery(string path)
    {
        await using var app = new AdminUiFixture();
        Assert.AreEqual(401, (await app.RequestAsync(path, method: "POST")).StatusCode);
        Assert.AreEqual(403, (await app.RequestAsync(path, ViewPermission, "POST")).StatusCode);
        Assert.AreEqual(400, (await app.RequestAsync(path, EditPermission, "POST", """{"virtualPath":"ads.txt"}""")).StatusCode);
        Assert.AreEqual(405, (await app.RequestAsync(path, EditPermission)).StatusCode);
    }

    [TestMethod]
    public async Task EditorCanSaveWithTheTokenAndCookieFromTheRenderedPage()
    {
        await using var app = new AdminUiFixture();
        var import = await app.RequestAsync(AdminUiFixture.Files + "/Import", EditPermission);
        var token = Bootstrap(import.Body, "vt-import-bootstrap").GetProperty("antiForgeryToken").GetString();
        var cookie = import.Headers.SetCookie.Single(value => value!.StartsWith(".AspNetCore.Antiforgery."))!.Split(';')[0];
        var path = AdminUiFixture.Files + "/SaveFile";
        const string json = """{"virtualPath":"ads.txt","siteId":"news","hostName":"news.example","content":"café"}""";
        string? saved = null;
        app.Content.SaveVirtualFileContentAsync("ads.txt", "news", "news.example", Arg.Any<Stream>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                using var reader = new StreamReader(call.Arg<Stream>(), leaveOpen: true);
                saved = await reader.ReadToEndAsync();
            });

        var response = await app.RequestAsync(path, EditPermission, "POST", json, token, cookie);

        Assert.AreEqual(200, response.StatusCode);
        Assert.AreEqual("café", saved);
        await app.Locations.Received(1).UpsertFileLocationAsync(Arg.Is<VirtualFileLocation>(file =>
            file.VirtualPath == "ads.txt" && file.SiteId == "news" && file.HostName == "news.example"), Arg.Any<CancellationToken>());
    }

    private static JsonElement Bootstrap(string html, string id)
    {
        var match = Regex.Match(html, $"<script type=\"application/json\" id=\"{id}\">(?<json>.*?)</script>", RegexOptions.Singleline);
        Assert.IsTrue(match.Success, $"Missing {id} bootstrap.");
        using var document = JsonDocument.Parse(match.Groups["json"].Value);
        return document.RootElement.Clone();
    }
}
