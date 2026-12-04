#if NET8_0
using EPiServer.Web;
#else
using EPiServer.Applications;
#endif

namespace DavidHome.Optimizely.VirtualText.TestWebsite.Business;

#if NET8_0
public class AlloySite(ISiteDefinitionResolver resolver)
{
    public ContentReference CurrentStartPage => SiteDefinition.Current.StartPage;
    public ContentReference StartPageFor(ContentReference content) => resolver.GetByContent(content, false)?.StartPage;
}
#else
public class AlloySite(IApplicationResolver resolver)
{
    public ContentReference CurrentStartPage => (resolver.GetByContext() as IRoutableApplication)?.EntryPoint;
    public ContentReference StartPageFor(ContentReference content) => (resolver.GetByContent(content, false) as IRoutableApplication)?.EntryPoint;
}
#endif
