"""Publish a verified package set to nuget.org, allowing same-commit retries."""

import os
from pathlib import Path
import re
import subprocess
import sys
import time
from urllib.error import HTTPError
from urllib.request import urlopen
from xml.etree import ElementTree as ET


def is_published(package_id, version, commit):
    name = package_id.lower()
    url = f"https://api.nuget.org/v3-flatcontainer/{name}/{version.lower()}/{name}.nuspec"
    try:
        with urlopen(url, timeout=30) as response:
            metadata = ET.parse(response).find("{*}metadata")
    except HTTPError as error:
        if error.code == 404:
            return False
        raise

    repository = metadata.find("{*}repository")
    if (metadata.findtext("{*}id", "").lower() != name
            or metadata.findtext("{*}version", "").split("+", 1)[0].lower() != version.lower()
            or repository is None or repository.get("commit") != commit):
        sys.exit(f"nuget.org already has {package_id} {version} with different or missing commit provenance")
    print(f"Verified {package_id} {version} already published from {commit}", flush=True)
    return True


def publish(directory, version, commit, api_key):
    release = re.fullmatch(r"refs/heads/release/([0-9]+\.[0-9]+\.[0-9]+)", os.environ["GITHUB_REF"])
    if release and not re.fullmatch(rf"{re.escape(release[1])}-beta\.[0-9]+", version):
        sys.exit(f"Expected {release[1]}-beta.N on {release[0]}, got {version}")
    suffix = f".{version}.nupkg"
    packages = sorted(path for path in directory.glob("*.nupkg") if path.name.endswith(suffix))
    if not packages or not api_key:
        sys.exit("Expected matching packages and a temporary key from NuGet/login")

    # Detect a conflicting version anywhere in the set before uploading more packages.
    pending = [p for p in packages if not is_published(p.name.removesuffix(suffix), version, commit)]
    for package in pending:
        result = subprocess.run(["dotnet", "nuget", "push", str(package), "--api-key", api_key,
                                 "--source", "https://api.nuget.org/v3/index.json"])
        if result.returncode == 0:
            continue
        # A competing push or a lost response can precede the public nuspec becoming visible.
        for delay in (0, 5, 15, 30):
            time.sleep(delay)
            if is_published(package.name.removesuffix(suffix), version, commit):
                break
        else:
            sys.exit(f"Upload failed for {package.name}. Retry after nuget.org has indexed earlier uploads.")


if __name__ == "__main__":
    publish(Path(sys.argv[1]), sys.argv[2], sys.argv[3], os.environ.get("NUGET_API_KEY"))
