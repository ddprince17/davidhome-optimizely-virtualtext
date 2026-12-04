using System.Text;
using Azure;
using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Controllers;
using DavidHome.Optimizely.VirtualText.Core.Services;
using DavidHome.Optimizely.VirtualText.Models;
using DavidHome.Optimizely.VirtualText.UI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DavidHome.Optimizely.VirtualText.Tests;

[TestClass]
public class FileAdminTests
{
    private readonly IVirtualFileContentService _content = Substitute.For<IVirtualFileContentService>();
    private readonly IVirtualFileLocationService _locations = Substitute.For<IVirtualFileLocationService>();
    private readonly IVirtualTextSiteService _sites = Substitute.For<IVirtualTextSiteService>();
    private readonly DefaultController _controller;

    public FileAdminTests()
    {
        var options = Substitute.For<IOptionsMonitor<VirtualTextOptions>>();
        options.CurrentValue.Returns(new VirtualTextOptions { MaxFileContentsPerPage = 1 });
        var bridge = new VirtualFileBridgeService(_content, _locations, options);
        _controller = new DefaultController(_locations, _content, _sites, Substitute.For<IVirtualTextPermissionService>(), bridge);
    }

    [TestMethod]
    [DataRow("news", "old.example", "news", "new.example")]
    [DataRow("news", null, "news", "new.example")]
    [DataRow("news", "old.example", null, null)]
    public async Task ImportMovesContentBeforeSwitchingItsIndexedLocation(string sourceSite, string? sourceHost,
        string? targetSite, string? targetHost)
    {
        using var cancellation = new CancellationTokenSource();
        var request = new DefaultController.ImportFileRequest
        {
            VirtualPath = "ads.txt", SourceSiteId = sourceSite, SourceHostName = sourceHost, TargetSiteId = targetSite, TargetHostName = targetHost
        };

        var result = await _controller.ImportFile(request, cancellation.Token);

        Assert.IsInstanceOfType<OkResult>(result);
        Received.InOrder(() =>
        {
            _content.MoveVirtualFileAsync("ads.txt", sourceSite, sourceHost, targetSite, targetHost, cancellation.Token);
            _locations.DeleteFileLocationAsync("ads.txt", sourceSite, sourceHost, cancellation.Token);
            _locations.UpsertFileLocationAsync(Arg.Is<VirtualFileLocation>(file =>
                file.VirtualPath == "ads.txt" && file.SiteId == targetSite && file.HostName == targetHost), cancellation.Token);
        });
    }

    [TestMethod]
    public async Task ImportInPlaceOnlyIndexesTheExistingContent()
    {
        var result = await _controller.ImportFile(new DefaultController.ImportFileRequest
        {
            VirtualPath = "ads.txt", SourceSiteId = "news", TargetSiteId = "news",
            SourceHostName = "news.example", TargetHostName = "news.example"
        }, default);

        Assert.IsInstanceOfType<OkResult>(result);
        Assert.IsFalse(_content.ReceivedCalls().Any());
        await _locations.DidNotReceiveWithAnyArgs().DeleteFileLocationAsync(default!);
        await _locations.Received(1).UpsertFileLocationAsync(Arg.Is<VirtualFileLocation>(file =>
            file.VirtualPath == "ads.txt" && file.SiteId == "news" && file.HostName == "news.example"));
    }

    [TestMethod]
    public async Task FailedImportLeavesBothLocationRecordsAlone()
    {
        _content.MoveVirtualFileAsync("ads.txt", null, null, "news", null)
            .Returns(Task.FromException(new IOException("Storage unavailable")));
        await Assert.ThrowsExactlyAsync<IOException>(() => _controller.ImportFile(new DefaultController.ImportFileRequest
        {
            VirtualPath = "ads.txt", TargetSiteId = "news"
        }, default));
        Assert.IsFalse(_locations.ReceivedCalls().Any());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ImportListSkipsRegisteredFilesAndOnlyOffersAPageWithImportableContent(bool lastFileIsNew)
    {
        var registered = new ContentServiceFile { VirtualPath = "ads.txt", SourceSiteId = "old-site", SourceHostName = "old.example" };
        var candidate = new ContentServiceFile { VirtualPath = "ads.txt", SourceSiteId = "old-site", SourceHostName = "new.example" };
        var tail = lastFileIsNew ? new ContentServiceFile { VirtualPath = "global.txt" } : registered;
        _content.ListFilePathsAsync(1).Returns(new PagedResult<ContentServiceFile> { Items = [registered], HasMore = true });
        _content.ListFilePathsAsync(2).Returns(new PagedResult<ContentServiceFile> { Items = [candidate], HasMore = true });
        _content.ListFilePathsAsync(3).Returns(new PagedResult<ContentServiceFile> { Items = [tail], HasMore = false });
        _locations.QueryFileLocationsAsync(Arg.Any<VirtualFileLocationQuery>()).Returns(call =>
            new PagedResult<VirtualFileLocation>
            {
                Items = call.Arg<VirtualFileLocationQuery>().HostName == registered.SourceHostName
                    ? [new() { VirtualPath = registered.VirtualPath, SiteId = registered.SourceSiteId, HostName = registered.SourceHostName }] : [],
                HasMore = false
            });
        _sites.Get("old-site").Returns((VirtualTextSite?)null);

        var json = (JsonResult)await _controller.ImportList();
        var page = (VirtualTextImportListResponse)json.Value!;
        var item = page.Items.Single();
        Assert.AreEqual("ads.txt", item.VirtualPath);
        Assert.IsTrue(item.IsUnknownSite);
        Assert.AreEqual("old-site", item.SelectedSiteId);
        Assert.AreEqual("new.example", item.SelectedHostName);
        Assert.AreEqual(lastFileIsNew, page.HasMore);
        Assert.AreEqual(lastFileIsNew ? 3 : (int?)null, page.NextPageNumber);
        if (page.NextPageNumber is int next)
        {
            var last = (VirtualTextImportListResponse)((JsonResult)await _controller.ImportList(next)).Value!;
            Assert.AreEqual("global.txt", last.Items.Single().VirtualPath);
            Assert.AreEqual("Default (All Sites)", last.Items.Single().SourceSiteName);
            Assert.IsFalse(last.HasMore);
        }
    }

    [TestMethod]
    [DataRow(null, "")]
    [DataRow("news", "news.example")]
    public async Task FileListFiltersByHostOnlyWhenASiteIsSelected(string? site, string expectedHost)
    {
        using var cancellation = new CancellationTokenSource();
        _sites.List().Returns([new VirtualTextSite("news", "News", ["news.example"])]);
        _locations.QueryFileLocationsFuzzyAsync(Arg.Is<VirtualFileLocationQuery>(query => query.PageNumber == 2 &&
            query.SiteId == (site ?? "") && query.HostName == expectedHost && query.VirtualPaths!.Single() == "ads"), cancellation.Token)
            .Returns(new PagedResult<VirtualFileLocation>
            {
                Items = [new() { VirtualPath = "ads.txt", SiteId = site ?? "removed-site", HostName = "news.example" }], HasMore = true
            });

        var result = (JsonResult)await _controller.FileList("ads", site, "news.example", 2, cancellation.Token);
        var page = (VirtualTextFileListResponse)result.Value!;
        Assert.IsTrue(page.HasMore);
        var file = page.Files.Single();
        Assert.AreEqual(site ?? "removed-site", file.SiteId);
        Assert.AreEqual(site is null ? "Unknown" : "News", file.SiteName);
        Assert.IsFalse(file.IsDefault);
    }

    [TestMethod]
    public async Task CopyWritesTheSourceBytesAndIndexesTheDestination()
    {
        using var source = new MemoryStream(Encoding.UTF8.GetBytes("café"));
        _content.GetVirtualFileContentAsync("ads.txt", null, null).Returns(source);
        using var destination = new MemoryStream();
        _content.SaveVirtualFileContentAsync("ads.txt", "news", "news.example", Arg.Any<Stream>())
            .Returns(call => call.Arg<Stream>().CopyToAsync(destination));

        var result = await _controller.CopyFile(new DefaultController.CopyFileRequest
        {
            VirtualPath = "ads.txt", TargetSiteId = "news", TargetHostName = "news.example"
        }, default);

        Assert.IsInstanceOfType<OkResult>(result);
        Assert.AreEqual("café", Encoding.UTF8.GetString(destination.ToArray()));
        Assert.IsFalse(source.CanRead, "Copy owns the stream it opened.");
        await _locations.Received(1).UpsertFileLocationAsync(Arg.Is<VirtualFileLocation>(file =>
            file.VirtualPath == "ads.txt" && file.SiteId == "news" && file.HostName == "news.example"));
    }

    [TestMethod]
    public async Task FailedCopyClosesTheSourceAndDoesNotIndexTheDestination()
    {
        using var source = new MemoryStream([1, 2, 3]);
        _content.GetVirtualFileContentAsync("ads.txt", "news", null).Returns(source);
        _content.SaveVirtualFileContentAsync("ads.txt", null, null, source)
            .Returns(Task.FromException(new IOException("Storage unavailable")));
        await Assert.ThrowsExactlyAsync<IOException>(() => _controller.CopyFile(new DefaultController.CopyFileRequest
        {
            VirtualPath = "ads.txt", SourceSiteId = "news"
        }, default));
        Assert.IsFalse(source.CanRead);
        Assert.IsFalse(_locations.ReceivedCalls().Any());
    }

    [TestMethod]
    public async Task FileContentAndCopyReturnNotFoundWhenTheContentProviderHasNoFile()
    {
        _content.GetVirtualFileContentAsync("missing.txt").Returns((Stream?)null);
        Assert.IsInstanceOfType<NotFoundResult>(await _controller.FileContent("missing.txt", null, null, default));
        Assert.IsInstanceOfType<NotFoundResult>(await _controller.CopyFile(new() { VirtualPath = "missing.txt" }, default));
        await _content.DidNotReceiveWithAnyArgs().SaveVirtualFileContentAsync(default, default, default, default!);
        Assert.IsFalse(_locations.ReceivedCalls().Any());
    }

    [TestMethod]
    public async Task FileContentTranslatesAzureNotFoundAndPropagatesOtherStorageErrors()
    {
        _content.GetVirtualFileContentAsync("missing.txt").Returns(Task.FromException<Stream?>(new RequestFailedException(404, "Missing blob")));
        Assert.IsInstanceOfType<NotFoundResult>(await _controller.FileContent("missing.txt", null, null, default));
        var unavailable = new RequestFailedException(503, "Storage unavailable");
        _content.GetVirtualFileContentAsync("busy.txt").Returns(Task.FromException<Stream?>(unavailable));
        Assert.AreSame(unavailable, await Assert.ThrowsExactlyAsync<RequestFailedException>(
            () => _controller.FileContent("busy.txt", null, null, default)));
    }

    [TestMethod]
    public async Task DeleteRemovesOnlyTheRequestedHostContentAndLocation()
    {
        using var cancellation = new CancellationTokenSource();
        var result = await _controller.DeleteFile(new()
        {
            VirtualPath = "ads.txt", SiteId = "news", HostName = "news.example"
        }, cancellation.Token);

        Assert.IsInstanceOfType<OkResult>(result);
        Received.InOrder(() =>
        {
            _content.DeleteVirtualFileContentAsync("ads.txt", "news", "news.example", cancellation.Token);
            _locations.DeleteFileLocationAsync("ads.txt", "news", "news.example", cancellation.Token);
        });
    }

    [TestMethod]
    public async Task InvalidPathsAndPagesReturnBadRequestBeforeAccessingStorage()
    {
        Assert.IsInstanceOfType<BadRequestObjectResult>(await _controller.ImportList(0));
        Assert.IsInstanceOfType<BadRequestObjectResult>(await _controller.FileList(null, null, null, -1));
        Assert.IsInstanceOfType<BadRequestObjectResult>(await _controller.FileContent(" ", null, null, default));
        Assert.IsInstanceOfType<BadRequestObjectResult>(await _controller.ImportFile(new(), default));
        Assert.IsInstanceOfType<BadRequestObjectResult>(await _controller.SaveFile(new(), default));
        Assert.IsInstanceOfType<BadRequestObjectResult>(await _controller.CopyFile(new(), default));
        Assert.IsInstanceOfType<BadRequestObjectResult>(await _controller.DeleteFile(new(), default));
        Assert.IsFalse(_locations.ReceivedCalls().Any());
        Assert.IsFalse(_content.ReceivedCalls().Any());
    }
}
