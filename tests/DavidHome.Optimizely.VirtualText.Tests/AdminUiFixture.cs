using System.Security.Claims;
using System.Security.Principal;
using System.Text;
using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Controllers;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Controllers;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Services;
using DavidHome.Optimizely.VirtualText.Integration;
using DavidHome.Optimizely.VirtualText.Plugin;
using DavidHome.Optimizely.VirtualText.UI;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace DavidHome.Optimizely.VirtualText.Tests;

internal sealed class AdminUiFixture : IAsyncDisposable
{
    internal const string Files = "/modules/DavidHome.Optimizely.VirtualText/Default";
    internal const string Robots = "/modules/DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt/RobotsAdmin";

    public IVirtualFileLocationService Locations { get; } = Substitute.For<IVirtualFileLocationService>();
    public IVirtualFileContentService Content { get; } = Substitute.For<IVirtualFileContentService>();
    public IVirtualTextSiteService Sites { get; } = Substitute.For<IVirtualTextSiteService>();
    public IRobotsIndexingPolicyService Policy { get; } = Substitute.For<IRobotsIndexingPolicyService>();

    private readonly WebApplication _app;
    private readonly RequestDelegate _pipeline;

    public AdminUiFixture()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = AppContext.BaseDirectory });
        var services = builder.Services;
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
        });
        var permissions = Substitute.For<IVirtualTextPermissionService>();
        permissions.IsPermitted(Arg.Any<IPrincipal>(), PluginPermissions.GroupName, Arg.Any<string>())
            .Returns(call => call.ArgAt<IPrincipal>(0).IsInRole(call.ArgAt<string>(2)));
        var modules = Substitute.For<IVirtualTextModuleService>();
        modules.GetResourcePath(Arg.Any<Type>(), Arg.Any<string>())
            .Returns(call => $"/modules/{call.Arg<Type>().Assembly.GetName().Name}/{call.Arg<string>()}");
        modules.GetClientResourcePath(Arg.Any<Type>(), Arg.Any<string>())
            .Returns(call => $"/assets/{call.Arg<Type>().Assembly.GetName().Name}/{call.Arg<string>()}");
        services.AddSingleton(permissions).AddSingleton(modules).AddSingleton(Sites).AddSingleton(Locations).AddSingleton(Content);
#if CMS12
        services.AddDavidHomeVirtualTextCms12(builder.Configuration).AddRobotsTxtCms12Extension(builder.Configuration);
#else
        services.AddDavidHomeVirtualTextCms13(builder.Configuration).AddRobotsTxtCms13Extension(builder.Configuration);
#endif
        services.AddSingleton(Policy).AddSingleton<IVirtualTextShellService, TestShell>();
        var mvc = services.AddControllersWithViews().ConfigureApplicationPartManager(parts => parts.ApplicationParts.Clear());
        foreach (var controller in new[] { typeof(DefaultController), typeof(RobotsAdminController) })
        {
            var assembly = controller.Assembly;
            mvc.AddApplicationPart(assembly);
            // The CMS supplies these module view locations when hosting the add-ons.
            mvc.AddRazorOptions(options => options.ViewLocationFormats.Add($"/Areas/{assembly.GetName().Name}/Views/{{1}}/{{0}}.cshtml"));
        }

        _app = builder.Build();
        var pipeline = new ApplicationBuilder(_app.Services);
        pipeline.UseRouting();
        pipeline.UseEndpoints(endpoints => endpoints.MapControllers());
        _pipeline = pipeline.Build();
    }

    public sealed record Response(int StatusCode, string Body, IHeaderDictionary Headers);

    public async Task<Response> RequestAsync(string path, string? permission = null, string method = "GET",
        string? json = null, string? antiforgeryToken = null, string? cookie = null)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Request.Method = method;
        http.Request.Scheme = "https";
        http.Request.Host = new HostString("editor.example");
        http.Request.Path = path;
        using var body = new MemoryStream();
        http.Response.Body = body;
        if (permission is not null)
        {
            http.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, "editor"), new Claim(ClaimTypes.Role, permission)], "test"));
        }
        using var requestBody = json is null ? null : new MemoryStream(Encoding.UTF8.GetBytes(json));
        if (requestBody is not null)
        {
            http.Request.Body = requestBody;
            http.Request.ContentType = "application/json";
            http.Request.ContentLength = requestBody.Length;
        }
        if (antiforgeryToken is not null)
        {
            http.Request.Headers["RequestVerificationToken"] = antiforgeryToken;
            http.Request.Headers.Cookie = cookie;
        }
        await _pipeline(http);
        return new Response(http.Response.StatusCode, Encoding.UTF8.GetString(body.ToArray()), http.Response.Headers);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private sealed class TestShell : IVirtualTextShellService
    {
        public Task ProcessAsync(VirtualTextShellComponent component, HttpContext http, TagHelperContext context,
            TagHelperOutput output, VirtualTextShellRenderOptions options)
        {
            if (component == VirtualTextShellComponent.NavigationWrapper)
            {
                return new VirtualTextCmsShellService().ProcessAsync(component, http, context, output, options);
            }
            output.SuppressOutput();
            return Task.CompletedTask;
        }
    }
}
