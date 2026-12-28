using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Services;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core.Models;
using DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Models;
using DavidHome.Optimizely.VirtualText.Plugin;
using DavidHome.Optimizely.VirtualText.Routing;
using DavidHome.Optimizely.VirtualText.UI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Controllers;

[AnyAuthorizePermission(PluginPermissions.GroupName, PluginPermissions.ViewPermissionsName, PluginPermissions.EditPermissionsName)]
[ModuleRoute(typeof(RobotsAdminController))]
public class RobotsAdminController : Controller
{
    private readonly IRobotsIndexingPolicyService _indexingPolicyService;
    private readonly IVirtualTextPermissionService _permissionService;
    private readonly IOptionsMonitor<RobotsTxtVirtualTextOptions> _optionsMonitor;

    [ViewData] public string? Title { get; set; }

    public RobotsAdminController(
        IRobotsIndexingPolicyService indexingPolicyService,
        IVirtualTextPermissionService permissionService,
        IOptionsMonitor<RobotsTxtVirtualTextOptions> optionsMonitor)
    {
        _indexingPolicyService = indexingPolicyService;
        _permissionService = permissionService;
        _optionsMonitor = optionsMonitor;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        Title = "Robots.txt Indexing";

        var environments = await _indexingPolicyService.ListVisibleEnvironmentsAsync(cancellationToken);
        var model = new RobotsTxtIndexViewModel
        {
            CurrentEnvironment = environments.FirstOrDefault(environment => environment.IsCurrent)?.EnvironmentName ?? string.Empty,
            Environments = environments,
            CanEdit = _permissionService.IsPermitted(User, PluginPermissions.GroupName, PluginPermissions.EditPermissionsName),
            DisableRobotsTxtManipulator = _optionsMonitor.CurrentValue.RobotsTxt.DisableRobotsTxtManipulator,
            DefaultManipulatorContent = _optionsMonitor.CurrentValue.RobotsTxt.DefaultManipulatorContent
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AnyAuthorizePermission(PluginPermissions.GroupName, PluginPermissions.EditPermissionsName)]
    public async Task<IActionResult> Save([FromForm] SaveRobotsEnvironmentSettingsRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.EnvironmentName))
        {
            TempData["RobotsError"] = "Environment name is required.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _indexingPolicyService.SaveEnvironmentSettingAsync(request.EnvironmentName, request.RobotsDirectivePreset, cancellationToken);
        }
        catch (ArgumentException e)
        {
            TempData["RobotsError"] = e.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["RobotsSuccess"] = $"Directive updated for '{request.EnvironmentName}'.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [AnyAuthorizePermission(PluginPermissions.GroupName, PluginPermissions.EditPermissionsName)]
    public async Task<IActionResult> Reset([FromForm] string environmentName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(environmentName))
        {
            TempData["RobotsError"] = "Environment name is required.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _indexingPolicyService.ResetEnvironmentSettingAsync(environmentName, cancellationToken);
        }
        catch (ArgumentException e)
        {
            TempData["RobotsError"] = e.Message;
            return RedirectToAction(nameof(Index));
        }

        TempData["RobotsSuccess"] = $"Directive reset to default for '{environmentName}'.";
        return RedirectToAction(nameof(Index));
    }
}
