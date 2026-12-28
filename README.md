# DavidHome.Optimizely.VirtualText

Virtual Text is an Optimizely CMS plugin to manage root-level text files (for example `robots.txt`, `ads.txt`, `security.txt`) from the CMS UI.

This repository also contains an optional RobotsTxt extension that adds indexing policy management and optional `robots.txt` manipulation behavior for non-production environments.

## Packages

Core plugin (3.x):

- `DavidHome.Optimizely.VirtualText.CMS12` for CMS12 / .NET 8, or `.CMS13` for CMS13 / .NET 10
- `DavidHome.Optimizely.VirtualText.Location.AzureTable`
- `DavidHome.Optimizely.VirtualText.Content.AzureBlob`

Optional RobotsTxt extension:

- `DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.CMS12` or `.CMS13`, matching the base adapter
- `DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Storage.AzureTable`

## Prerequisites

- .NET 8 for a CMS12 host, or .NET 10 for a CMS13 host; .NET 10 SDK to build this repository
- Optimizely CMS solution
- Azure Storage connection string (for Blob + Table providers)

## Install In Your Optimizely Solution

Add package references to your web project (`.csproj`). This example uses CMS13; use the `.CMS12` adapters for CMS12. See [migration instructions](docs/cms-adapters.md) for changes from 1.x or 2.x:

```xml
<ItemGroup>
  <PackageReference Include="DavidHome.Optimizely.VirtualText.CMS13" Version="3.*" />
  <PackageReference Include="DavidHome.Optimizely.VirtualText.Location.AzureTable" Version="3.*" />
  <PackageReference Include="DavidHome.Optimizely.VirtualText.Content.AzureBlob" Version="3.*" />

  <!-- Optional -->
  <PackageReference Include="DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.CMS13" Version="3.*" />
  <PackageReference Include="DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt.Storage.AzureTable" Version="3.*" />
</ItemGroup>
```

## Configure `appsettings.json`

All settings are optional and have defaults. The following example shows all available settings:

```json
{
  "ConnectionStrings": {
    "EPiServerAzureBlobs": "<your-azure-storage-connection-string>"
  },
  "DavidHome": {    
    "VirtualText": {
      "MaxFileLocationsPerPage": 50,
      "MaxFileContentsPerPage": 50,
      "RobotsTxt": {
        "DisableRobotsTxtManipulator": false,
        "DefaultManipulatorContent": "User-agent: *\nDisallow: /\n"
      }
    }
  }
}
```

## Register Services

In `Startup.ConfigureServices` (or equivalent):

```csharp
services
    .AddCms()
    .AddDavidHomeVirtualTextCms13(Configuration)
    .AddAzureTableLocation(Configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))
    .AddAzureBlobContent(Configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"))

    // Optional RobotsTxt extension
    .AddRobotsTxtCms13Extension(Configuration)
    .AddAzureTableRobotsTxtStorage(Configuration.GetSection("ConnectionStrings:EPiServerAzureBlobs"));
```

## Register Middleware / App Initialization

In `Startup.Configure`:

```csharp
app.UseDavidHomeVirtualText()
   .UseAzureTableFileLocation()
   .UseAzureBlobFileStorage()

   // Optional RobotsTxt extension
   .UseRobotsTxtExtension()
   .UseAzureTableRobotsTxtStorage();
```

Both CMS12 and CMS13 Alloy hosts need MVC controller endpoints for the editor, import and robots settings pages. The stock Alloy `MapContent()` call serves published CMS content and VirtualText file routes. Add `MapControllers()` in the same endpoint block after authentication and authorization.

```csharp
app.UseEndpoints(endpoints =>
{
    endpoints.MapControllers();
    endpoints.MapContent();
});
```

## Permissions

Virtual Text uses a permission group:

- Group: `VirtualText-Settings`
- View: `View-Permissions`
- Edit: `Edit-Permissions`

Grant these to the appropriate editor/admin roles in Optimizely.

## Notes About RobotsTxt Extension

- Environment policies are used to emit robots directives (for example `X-Robots-Tag` / robots meta behavior).
- The optional `robots.txt` manipulator only applies in non-production environments.
- Manipulator behavior is configurable through:
  - `DavidHome:VirtualText:RobotsTxt:DisableRobotsTxtManipulator`
  - `DavidHome:VirtualText:RobotsTxt:DefaultManipulatorContent`

## Local Development (This Repository)

Build frontend assets:

```bash
cd src/DavidHome.Optimizely.VirtualText/Frontend
npm ci
npm run build

cd ../../DavidHome.Optimizely.VirtualText.Extensions.RobotsTxt/Frontend
npm ci
npm run build
```

Build solution:

```bash
dotnet restore DavidHome.Optimizely.VirtualText.sln --locked-mode
dotnet build DavidHome.Optimizely.VirtualText.sln --no-restore -c Release
dotnet test tests/DavidHome.Optimizely.VirtualText.Tests/DavidHome.Optimizely.VirtualText.Tests.csproj --no-build --no-restore -c Release
```

Run the live Alloy browser suite with `bash tests/browser/run.sh 12` or `bash tests/browser/run.sh 13`. [Host requirements and browser fixtures](docs/cms-adapters.md#running-the-alloy-browser-tests)

For package validation, NuGet credentials and release triggers, see the [GitHub Actions release setup](CONTRIBUTING.md#github-actions-releases).
