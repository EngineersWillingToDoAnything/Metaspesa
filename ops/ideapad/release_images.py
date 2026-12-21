"""Validate the exact image set before pulling or installing a release."""

import re
from typing import Any, cast

IMAGES = {
    "server": "gianluisdiana/metaspesa_rest_api",
    "client": "gianluisdiana/metaspesa_client",
    "scraper": "gianluisdiana/metaspesa_scraper",
    "console": "gianluisdiana/metaspesa_console",
}
DIGEST = re.compile(r"^sha256:[0-9a-f]{64}$")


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
