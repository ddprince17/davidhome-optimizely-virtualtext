using DavidHome.Optimizely.VirtualText.Contracts;
using DavidHome.Optimizely.VirtualText.Core.Controllers;
using DavidHome.Optimizely.VirtualText.Models;
using EPiServer.Web;

namespace DavidHome.Optimizely.VirtualText.Integration;

public sealed class VirtualTextCmsController(IVirtualTextCmsIntegration cms, IVirtualFileContentService content,
    IEnumerable<IVirtualFileContentManipulator> manipulators) : VirtualTextController(cms, content, manipulators), IRenderTemplate<VirtualTextRoutedData>;
