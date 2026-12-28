using System.Security.Principal;

namespace DavidHome.Optimizely.VirtualText.UI;

public interface IVirtualTextPermissionService
{
    bool IsPermitted(IPrincipal principal, string group, string name);
}
