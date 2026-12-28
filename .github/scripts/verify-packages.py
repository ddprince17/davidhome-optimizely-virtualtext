"""Check the NuGet artifacts produced by the release build. Run from the repo root."""

import io
import sys
import xml.etree.ElementTree as ET
from pathlib import Path
from zipfile import ZipFile


BASE = "DavidHome.Optimizely.VirtualText"
MODULE_ASSETS = {
    BASE: {
        "virtualtext-app.js", "virtualtext-app.css",
        "virtualtext-import.js", "virtualtext-import.css",
        "monaco-editor.editor.worker.js",
    },
    BASE + ".Extensions.RobotsTxt": {"robotstxt-app.js", "robotstxt-app.css"},
}


def verify_module(package, project, version):
    name = project.stem
    module_path = f"contentFiles/any/any/modules/_protected/{name}/{name}.zip"
    resources = project.parent / "ClientResources"
    assets = {f.relative_to(resources).as_posix(): f for f in resources.rglob("*") if f.is_file()}
    missing = MODULE_ASSETS[name] - assets.keys()
    if missing:
        sys.exit(f"{name}: missing production assets {sorted(missing)}")
    if package.read(f"buildTransitive/{name}.targets") != (project.parent / "msbuild/CopyZipFiles.targets").read_bytes():
        sys.exit(f"{name}: incorrect module copy target")
    with ZipFile(io.BytesIO(package.read(module_path))) as module:
        config = ET.fromstring(module.read("module.config"))
        if config.get("name") != name or config.get("clientResourceRelativePath") != version:
            sys.exit(f"{name}: module.config does not identify the packaged module and version")
        entries = {entry.filename for entry in module.infolist() if not entry.is_dir()}
        if entries != {"module.config"} | {f"{version}/{asset}" for asset in assets}:
            sys.exit(f"{name}: module ZIP file list differs from the production build")
        for asset, source in assets.items():
            if module.read(f"{version}/{asset}") != source.read_bytes():
                sys.exit(f"{name}: packaged asset differs from {source}")
    print(f"  {name}: verified {len(assets)} versioned frontend assets")


def verify_packages(directory, full_version, commit):
    # NuGet strips build metadata from package filenames and dependency versions.
    version = full_version.split("+", 1)[0]
    projects = {p.stem: p for p in Path("src").glob("*/*.csproj")}
    expected = {f"{name}.{version}.nupkg" for name in projects}
    actual = {p.name for p in directory.glob("*.nupkg")}
    if not projects or actual != expected:
        sys.exit(f"Package set mismatch: missing {sorted(expected - actual)}, unexpected {sorted(actual - expected)}")
    for name, project in sorted(projects.items()):
        with ZipFile(directory / f"{name}.{version}.nupkg") as package:
            metadata = ET.fromstring(package.read(f"{name}.nuspec")).find("{*}metadata")
            if metadata.findtext("{*}id") != name or metadata.findtext("{*}version") != full_version:
                sys.exit(f"{name}: nuspec ID or version differs from the build")
            if metadata.find("{*}repository").get("commit") != commit:
                sys.exit(f"{name}: nuspec repository commit differs from {commit}")
            for dependency in metadata.findall(".//{*}dependency"):
                if dependency.get("id") in projects and dependency.get("version") != version:
                    sys.exit(f"{name}: mismatched dependency {dependency.attrib}")
            frameworks = {"CMS12": {"net8.0"}, "CMS13": {"net10.0"}}.get(
                name.split(".")[-1], {"net8.0", "net10.0"}
            )
            assemblies = {p for p in package.namelist() if p.startswith("lib/") and p.endswith(".dll")}
            if assemblies != {f"lib/{tfm}/{name}.dll" for tfm in frameworks}:
                sys.exit(f"{name}: unexpected assemblies {sorted(assemblies)}")
            if name in MODULE_ASSETS:
                verify_module(package, project, full_version)
    print(f"Verified {len(projects)} packages for {full_version} at {commit}")


if __name__ == "__main__":
    if len(sys.argv) != 4:
        sys.exit("Usage: verify-packages.py PACKAGE_DIRECTORY FULL_SEMVER COMMIT_SHA")
    verify_packages(Path(sys.argv[1]), sys.argv[2], sys.argv[3])
