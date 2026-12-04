"""Build and publish real web consumers from this run's NuGet packages."""

import json
import os
from pathlib import Path
import subprocess
import sys
from tempfile import TemporaryDirectory
from xml.etree import ElementTree as ET
from zipfile import ZipFile


BASE = "DavidHome.Optimizely.VirtualText"


def test_consumer(work, packages, version, cms, tfm):
    project = work / f"CMS{cms}"
    project.mkdir()
    (project / "Consumer.csproj").write_text(f"""<Project Sdk="Microsoft.NET.Sdk.Web">
  <PropertyGroup><TargetFramework>{tfm}</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup>
  <ItemGroup>
    <PackageReference Include="{BASE}.CMS{cms}" Version="[{version}]" />
    <PackageReference Include="{BASE}.Extensions.RobotsTxt.CMS{cms}" Version="[{version}]" />
  </ItemGroup>
</Project>
""")
    (project / "Program.cs").write_text(f"""var builder = WebApplication.CreateBuilder(args);
builder.Services.AddDavidHomeVirtualTextCms{cms}(builder.Configuration)
    .AddRobotsTxtCms{cms}Extension(builder.Configuration);
Console.WriteLine(typeof(EPiServer.Core.IContent).Assembly.GetName());
""")
    published = work / f"publish{cms}"
    env = {**os.environ, "NUGET_PACKAGES": str(work / "cache")}
    for args in [
        ["restore", "--configfile", str(work / "nuget.config")],
        ["build", "-c", "Release", "--no-restore"],
        ["publish", "-c", "Release", "--no-build", "--no-restore", "-o", str(published)],
        [str(published / "Consumer.dll")],
    ]:
        subprocess.run(["dotnet", *args], cwd=project, env=env, check=True)

    libraries = json.loads((project / "obj/project.assets.json").read_text())["targets"][tfm]
    versions = {key.split("/")[0].lower(): key.split("/")[1] for key in libraries}
    for package in ("episerver.cms.core", "episerver.cms.aspnetcore.mvc", "episerver.cms.ui.core"):
        if versions[package].split(".")[0] != str(cms):
            sys.exit(f"CMS{cms}: resolved {package} {versions[package]}")
    for module in (BASE, BASE + ".Extensions.RobotsTxt"):
        relative = Path("modules/_protected") / module / f"{module}.zip"
        with ZipFile(packages / f"{module}.{version}.nupkg") as archive:
            expected = archive.read(f"contentFiles/any/any/{relative.as_posix()}")
        for root in (project, project / "bin/Release" / tfm, published):
            installed = root / relative
            if installed.read_bytes() != expected:
                sys.exit(f"Wrong module archive in {installed}")
    print(f"CMS{cms}/{tfm}: native CMS {versions['episerver.cms.core']}, both module ZIPs verified", flush=True)


if __name__ == "__main__":
    packages, version = Path(sys.argv[1]).resolve(), sys.argv[2]
    with TemporaryDirectory() as directory:
        work = Path(directory)
        config = ET.parse("nuget.config")
        sources = config.find("packageSources")
        mapping = ET.SubElement(config.getroot(), "packageSourceMapping")
        for source in sources.findall("add"):
            ET.SubElement(ET.SubElement(mapping, "packageSource", key=source.get("key")), "package", pattern="*")
        ET.SubElement(sources, "add", key="build", value=str(packages))
        local = ET.SubElement(mapping, "packageSource", key="build")
        ET.SubElement(local, "package", pattern=BASE + "*")
        config.write(work / "nuget.config", encoding="utf-8", xml_declaration=True)
        test_consumer(work, packages, version, 12, "net8.0")
        test_consumer(work, packages, version, 13, "net10.0")
