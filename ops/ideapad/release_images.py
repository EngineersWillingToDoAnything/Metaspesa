"""Validate the exact image set before pulling or installing a release."""

import re
from typing import Any, TypedDict, cast

IMAGES = {
    "server": "gianluisdiana/metaspesa_rest_api",
    "client": "gianluisdiana/metaspesa_client",
    "scraper": "gianluisdiana/metaspesa_scraper",
    "console": "gianluisdiana/metaspesa_console",
}
DIGEST = re.compile(r"^sha256:[0-9a-f]{64}$")
VERSION = re.compile(r"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$")


class Manifest(TypedDict):
    version: str
    commit: str
    images: dict[str, str]


def version_key(version: str) -> tuple[int, ...]:
    if not VERSION.fullmatch(version):
        raise ValueError(f"Invalid release version: {version}")
    return tuple(map(int, version.split(".")))


def read_manifest(data: object) -> Manifest:
    if not isinstance(data, dict):
        raise ValueError("Invalid release manifest")
    data = cast(dict[str, object], data)
    version = data.get("version")
    commit = data.get("commit")
    if not isinstance(version, str) or not VERSION.fullmatch(version):
        raise ValueError("Invalid manifest version")
    if not isinstance(commit, str) or not re.fullmatch(r"[0-9a-f]{40}", commit):
        raise ValueError("Invalid release commit")
    return Manifest(
        version=version, commit=commit, images=pinned_images(data.get("images"))
    )


def pinned_images(images: object) -> dict[str, str]:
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
    return references
