using DavidHome.Optimizely.VirtualText.UI;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace DavidHome.Optimizely.VirtualText.Plugin;

/// <summary>
/// Allows access authorization to any of the specified name under a certain group.
/// </summary>
public class AnyAuthorizePermissionAttribute : ActionFilterAttribute, IAuthorizationFilter
{
    private readonly string _group;
    private readonly IReadOnlyCollection<string> _permissions;
    
    public AnyAuthorizePermissionAttribute(string groupName, params string[] names)
    {
        _group = groupName;
        _permissions = names;
    }

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var permissionService = context.HttpContext.RequestServices.GetRequiredService<IVirtualTextPermissionService>();
        var user = context.HttpContext.User;

        if (_permissions.Any(permission => permissionService.IsPermitted(user, _group, permission)))
        {
            return;
        }

        var userAuthenticated = user.Identity?.IsAuthenticated ?? false;
        
        context.Result = userAuthenticated ? new ForbidResult() : new ChallengeResult();
    }
}