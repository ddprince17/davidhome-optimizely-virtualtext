namespace DavidHome.Optimizely.VirtualText.UI;

public interface IVirtualTextModuleService
{
    string GetResourcePath(Type moduleType, string path);
    string GetClientResourcePath(Type moduleType, string path);
}

/// <summary>UI modules enabled by VirtualText and its optional extensions.</summary>
public sealed class VirtualTextUiOptions
{
    public IList<Type> Modules { get; } = new List<Type>();
}
