using System.Reflection;
using DavidHome.Optimizely.VirtualText.UI;
using DavidHome.Optimizely.VirtualText.Routing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace DavidHome.Optimizely.VirtualText.Integration;

internal sealed class VirtualTextModuleRouteConvention(IVirtualTextModuleService modules) : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        foreach (var controller in application.Controllers)
        {
            ApplyRoutes(controller.Selectors, controller.Attributes.OfType<ModuleRouteAttribute>());
            foreach (var action in controller.Actions)
            {
                ApplyRoutes(action.Selectors, action.Attributes.OfType<ModuleRouteAttribute>());
            }
        }
    }

    private void ApplyRoutes(IList<SelectorModel> selectors, IEnumerable<ModuleRouteAttribute> attributes)
    {
        var routes = attributes.ToArray();
        if (routes.Length == 0)
        {
            return;
        }

        var templates = selectors.ToArray();
        selectors.Clear();
        foreach (var route in routes)
        {
            foreach (var original in templates.Length == 0 ? new[] { new SelectorModel() } : templates)
            {
                var selector = new SelectorModel(original)
                {
                    AttributeRouteModel = new AttributeRouteModel(new RouteAttribute(modules.GetResourcePath(route.ModuleType, route.Template))
                    {
                        Order = route.Order ?? 0, Name = route.Name ?? route.ModuleType.Assembly.GetName().Name
                    })
                };
                selectors.Add(selector);
            }
        }
    }
}
