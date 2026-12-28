using System.Security.Principal;
using DavidHome.Optimizely.VirtualText.UI;
using DavidHome.Optimizely.VirtualText.Plugin;
using EPiServer.DataAnnotations;
using EPiServer.Security;
using EPiServer.Shell;

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextCmsPermissionService(PermissionService permissions) : IVirtualTextPermissionService
{
    public bool IsPermitted(IPrincipal principal, string group, string name) => permissions.IsPermitted(principal, new PermissionType(group, name));
}

public sealed class VirtualTextCmsModuleService : IVirtualTextModuleService
{
    public string GetResourcePath(Type moduleType, string path) => Paths.ToResource(moduleType, path);
    public string GetClientResourcePath(Type moduleType, string path) => Paths.ToClientResource(moduleType, path);
}

[PermissionTypes]
public static class VirtualTextCmsPermissions
{
    public static PermissionType ViewSettings { get; } = new(PluginPermissions.GroupName, PluginPermissions.ViewPermissionsName);
    public static PermissionType EditSettings { get; } = new(PluginPermissions.GroupName, PluginPermissions.EditPermissionsName);
}
