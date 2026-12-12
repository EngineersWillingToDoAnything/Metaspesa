#!/usr/bin/env python3
"""Pull the latest published Metaspesa images without changing running services."""

import json
import os
import re
import subprocess
import sys
import tempfile
from pathlib import Path
from typing import Any, cast
from urllib.error import HTTPError
from urllib.request import Request, urlopen

REPOSITORY = "EngineersWillingToDoAnything/Metaspesa"
API = f"https://api.github.com/repos/{REPOSITORY}/releases/latest"
IMAGES = {
    "server": "gianluisdiana/metaspesa_rest_api",
    "client": "gianluisdiana/metaspesa_client",
    "scraper": "gianluisdiana/metaspesa_scraper",
    "migrations": "gianluisdiana/metaspesa_migrations",
}
VERSION = re.compile(r"^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$")
DIGEST = re.compile(r"^sha256:[0-9a-f]{64}$")
STATE = Path("/var/lib/metaspesa-release-pull/manifest.json")


def get_json(url: str) -> Any:
    request = Request(
        url,
        headers={
            "Accept": "application/vnd.github+json",
            "User-Agent": "metaspesa-image-pull",
        },
    )
    with urlopen(request, timeout=30) as response:
        return json.load(response)


def main() -> None:
    try:
        release = get_json(API)
    except HTTPError as error:
        if error.code == 404:
            print("No published release is available yet.")
            return
        raise
    if not isinstance(release, dict):
        raise TypeError("Invalid GitHub release response")
    release = cast(dict[str, Any], release)
    tag = release.get("tag_name")
    assets = release.get("assets")
    if (
        not isinstance(tag, str)
        or not VERSION.fullmatch(tag)
        or not isinstance(assets, list)
    ):
        raise ValueError("Invalid release version or assets")
    matches: list[dict[str, Any]] = []
    for asset in cast(list[Any], assets):
        if isinstance(asset, dict):
            item = cast(dict[str, Any], asset)
            if item.get("name") == "manifest.json":
                matches.append(item)
    expected_url = (
        f"https://github.com/{REPOSITORY}/releases/download/{tag}/manifest.json"
    )
    if len(matches) != 1 or matches[0].get("browser_download_url") != expected_url:
        raise ValueError("Release does not contain the expected manifest")
    manifest = get_json(expected_url)
    if not isinstance(manifest, dict):
        raise TypeError("Invalid release manifest")
    manifest = cast(dict[str, Any], manifest)
    if manifest.get("version") != tag[1:]:
        raise ValueError("Manifest version does not match the release")
    commit = manifest.get("commit")
    images = manifest.get("images")
    if not isinstance(commit, str) or not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise ValueError("Invalid release commit")
    if not isinstance(images, dict):
        raise TypeError("Manifest must identify all four images")
    images = cast(dict[str, Any], images)
    if set(images) != set(IMAGES):
        raise ValueError("Manifest must identify all four images")
    references: dict[str, str] = {}
    for name, image in IMAGES.items():
        reference = images[name]
        if (
            not isinstance(reference, str)
            or not reference.startswith(image + "@")
            or not DIGEST.fullmatch(reference.removeprefix(image + "@"))
        ):
            raise ValueError(f"Invalid image digest for {name}")
        references[name] = reference
    for reference in references.values():
        subprocess.run(["docker", "pull", reference], check=True)
    STATE.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.NamedTemporaryFile(
        mode="w", encoding="utf-8", dir=STATE.parent, delete=False
    ) as output:
        json.dump(manifest, output, indent=2)
        output.write("\n")
        temporary = output.name
    os.replace(temporary, STATE)
    print(f"Pulled all images for {tag}; running services were not changed.")


if __name__ == "__main__":
    try:
        main()
    except (OSError, TypeError, ValueError, subprocess.CalledProcessError) as error:
        print(f"Image pull failed: {error}", file=sys.stderr)
        sys.exit(1)
