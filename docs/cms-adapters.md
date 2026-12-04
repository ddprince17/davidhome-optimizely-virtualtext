# CMS12 and CMS13 support

DavidHome.Optimizely.VirtualText 3.x supports both CMS versions in one release line.

| Consumer | Adapter target | Shared package targets |
| --- | --- | --- |
| Optimizely CMS12 | .NET 8 (`net8.0`) | `net8.0;net10.0` |
| Optimizely CMS13 | .NET 10 (`net10.0`) | `net8.0;net10.0` |

Install the adapter for your application's CMS version. Use one CMS adapter per feature in an application, and keep packages from this repository on the same release version. An application targeting .NET 10 while remaining on CMS12 can use the CMS12 adapter's .NET 8 assets.

Business code stays in the existing common projects, which have no EPiServer package or assembly references. Native SDK calls are compiled into the local CMS adapters. `src/Adapters.Shared` is linked into both adapters so changes to common integration behavior are maintained once. Small CMS-specific branches preserve native API differences. The optional UI integrations have their own adapter packages.

CMS12 continues to use site-definition identities; CMS13 continues to use application identities. Existing storage keys and identifiers remain version-specific. Installing these releases does not migrate content, configuration, or stored files between CMS versions.

## Migrating from VirtualText 1.x or 2.x

1. Reference `DavidHome.Optimizely.VirtualText.CMS12` or `.CMS13`, version 3.x. The adapter includes the shared core, contracts, models and UI. Upgrade the Azure storage packages to the same 3.x version.
2. If using Robots.txt, reference `DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.CMS12` or `.CMS13`, matching the base adapter. Upgrade its storage package to the same version.
3. Use the selected CMS registration methods; the provider configuration and application initialization chain remain unchanged.

```csharp
services.AddCms()
    .AddDavidHomeVirtualTextCms12(Configuration)
    .AddAzureTableLocation(Configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))
    .AddAzureBlobContent(Configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))
    .AddRobotsTxtCms12Extension(Configuration)
    .AddAzureTableRobotsTxtStorage(Configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"));

app.UseDavidHomeVirtualText()
    .UseAzureTableFileLocation()
    .UseAzureBlobFileStorage()
    .UseRobotsTxtExtension()
    .UseAzureTableRobotsTxtStorage();

// CMS13: use AddDavidHomeVirtualTextCms13 and AddRobotsTxtCms13Extension.
```

The lower-level `AddDavidHomeVirtualText` and `AddRobotsTxtExtension` names remain available for custom integrations; normal CMS applications use the adapter methods above to register native routing, permissions and shell services.

`IVirtualTextCmsIntegration` handles CMS initialization and routed-file extraction. `IVirtualTextSiteService` returns string site IDs, display names and host names. `IVirtualTextPermissionService`, `IVirtualTextModuleService` and `IVirtualTextShellService` cover only this package's UI needs. Native permission attributes and menu providers live in the selected adapters.

Shared UI layouts use `virtualtext-*` tag helpers instead of native `epi-*` helpers; the adapter renders the selected CMS shell. Resource URLs and module routes still point to the existing shared UI assembly names, so the protected modules and zip names are preserved. Custom layouts based on the old views should adopt these helpers and `IVirtualTextModuleService`. `PluginPermissions` retains the group and permission-name constants; callers of its former native `PermissionType` fields should use `IVirtualTextPermissionService.IsPermitted`.

One partial router handles current routable start pages and re-reads them when resolving a request or outgoing URL. Site/application updates therefore do not require registering new router instances. Host selection and content transformation stay in shared code.

CMS12 continues storing site GUIDs in `N` format; CMS13 continues storing application names. There is no automatic migration between them. Permissions retain `VirtualText-Settings`, `View-Permissions`, and `Edit-Permissions`.

## Maintaining the new release line

Use the .NET 10 SDK to build the repository. It compiles both targets; consumers of the CMS12 packages can use a .NET 8 application. The tests compile separately against the two native SDKs. `RollForward=Major` lets the .NET 8 test target run when only a newer runtime is installed; install .NET 8 separately when testing its runtime behavior is required.

```bash
dotnet restore DavidHome.Optimizely.VirtualText.sln --locked-mode
dotnet build DavidHome.Optimizely.VirtualText.sln --no-restore -c Release
dotnet test tests/DavidHome.Optimizely.VirtualText.Tests/DavidHome.Optimizely.VirtualText.Tests.csproj --no-build --no-restore -c Release
dotnet pack DavidHome.Optimizely.VirtualText.sln --no-build --no-restore -c Release -o out
```

GitVersion starts the new line at 3.0.0. Every common and adapter package receives that same repository version. Make subsequent feature and bug fixes here; both CMS adapters are built, tested, and packed by the same CI pipeline. Central package versions constrain native EPiServer dependencies to the selected CMS major, and checked-in lock files cover both targets.

When the current checkout is still on the previous tagged commit, GitVersion reports that tag until these changes are committed. The `next-version` configuration applies to the next commit; the existing release tags are preserved.

## Running the Alloy browser tests

The solution contains the existing Alloy `TestWebsite` for CMS13 and a `TestWebsite.CMS12` project that shares its models, Razor views and static assets. Each project uses its native UI packages, adapter, and protected module directory. Both hosts call `MapControllers()` for the plugin's MVC actions and `MapContent()` for Alloy and the public text routes. A stock Alloy site that maps only content returns 404 on the plugin menu links. The native shell uses `/EPiServer/` on CMS12 and `/Optimizely/` on CMS13. [Optimizely CMS12 Alloy installation](https://docs.optimizely.com/cms-12/docs/installing-optimizely-net-5)

Run either matrix job from a Linux x64 checkout with Bash, OpenSSL, Docker, Node 22.12+ and the .NET 10 SDK. Install the ASP.NET Core 8 runtime for CMS12 and the ASP.NET Core 10 runtime for CMS13. The runner checks the installed runtime and the versions reported by the live host. Docker must be able to run the pinned Microsoft SQL Server Developer and Azurite images. For Playwright's Linux browser dependencies, run `npm ci --prefix tests/browser` and `tests/browser/node_modules/.bin/playwright install-deps chromium` when provisioning the runner.

```bash
bash tests/browser/run.sh 12
bash tests/browser/run.sh 13
```

Each invocation installs locked npm dependencies, builds both plugin frontends, restores the host in NuGet locked mode, and publishes it to a temporary directory. It starts fresh SQL Server and Azurite containers on dynamically allocated loopback ports, creates the CMS database, and starts the matching published site. The `BrowserTests` environment creates a published Alloy home and child page, an unimported blob, a stored robots file, and two CMS identity users with view or edit permissions. The login password is generated for each invocation. The runner removes its host, containers and temporary directory on exit. Run the two commands sequentially in one checkout or use separate checkouts for parallel CI jobs.

Playwright drives the native login form and shell menu, the bundled Monaco editor, Azure-backed file and import actions, and robots settings. It checks the anonymous public content, site and host routing, site GUID on CMS12 and application name on CMS13, non-production robots file transformation, and the public robots header and meta tag after saving and resetting a policy. After the browser closes, the runner shuts down the host and fails the job if the host logged an error or critical event.

| Optional environment variable | Purpose |
| --- | --- |
| `VIRTUALTEXT_BUILD_DOTNET` | Path to the .NET SDK executable. Defaults to `dotnet`. |
| `VIRTUALTEXT_RUNTIME_DOTNET` | Path to the executable that has the matching ASP.NET Core runtime. Defaults to `dotnet`. |
| `VIRTUALTEXT_CHROME_PATH` | Use an installed Chrome or Chromium executable. By default the runner installs Playwright's pinned Chromium. |
| `VIRTUALTEXT_RESULTS_DIR` | Absolute directory for Playwright results and failure screenshots to keep after exit. Use a separate directory per job. |

To apply the robots policy to a site's Razor markup, import `@addTagHelper *, DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Core` and include a robots meta tag with the site's default value. The Alloy layout uses `<meta name="robots" content="index, follow" />`.
