"""Publish a release from a verified commit; existing image digests are never rebuilt."""

import json
import os
import re
import subprocess
import sys
import tempfile
from pathlib import Path

IMAGES = {
    "server": (
        "metaspesa_rest_api",
        "apps/server",
        "apps/server/src/RestApi/Dockerfile",
    ),
    "console": (
        "metaspesa_console",
        "apps/server",
        "apps/server/src/JobConsole/Dockerfile",
    ),
    "client": ("metaspesa_client", "apps/client", "apps/client/Dockerfile"),
    "scraper": ("metaspesa_scraper", "apps/scraper", "apps/scraper/Dockerfile"),
}
VERSION = re.compile(r"^v(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$")
DIGEST = re.compile(r"^sha256:[0-9a-f]{64}$")


def run(*command: str, check: bool = True) -> subprocess.CompletedProcess[str]:
    result = subprocess.run(command, check=False, text=True, capture_output=True)
    if check and result.returncode:
        raise RuntimeError(
            f"command failed: {command[0]} {command[1]}: {result.stderr}"
        )
    return result


def version(tag: str) -> tuple[int, int, int] | None:
    match = VERSION.fullmatch(tag)
    return (int(match[1]), int(match[2]), int(match[3])) if match else None


def required_version(tag: str) -> tuple[int, int, int]:
    parsed = version(tag)
    if parsed is None:
        raise ValueError(f"Invalid release tag: {tag}")
    return parsed


def main():
    target = os.environ["RELEASE_COMMIT"]
    repository = os.environ["GITHUB_REPOSITORY"]
    owner = "gianluisdiana"
    pages = json.loads(
        run(
            "gh",
            "api",
            "--paginate",
            "--slurp",
            f"repos/{repository}/releases?per_page=100",
        ).stdout
    )
    releases = [release for page in pages for release in page]
    known = [r for r in releases if version(r["tag_name"])]
    completed = [r for r in known if not r["draft"] and not r["prerelease"]]
    base: str = (
        max(completed, key=lambda r: required_version(r["tag_name"]))["tag_name"]
        if completed
        else "v0.1.0"
    )
    if run("git", "merge-base", "--is-ancestor", base, target, check=False).returncode:
        raise RuntimeError(
            "latest release is not an ancestor of the target; refusing an out-of-order release"
        )
    if run("git", "rev-parse", f"{base}^{{commit}}").stdout.strip() == target:
        print("Commit already released")
        return

    marker = f"Release commit: {target}"
    drafts = [r for r in known if r["draft"] and r.get("body") == marker]
    if len(drafts) > 1:
        raise RuntimeError("multiple drafts exist for this commit")
    if drafts:
        draft = drafts[0]
        tag = draft["tag_name"]
        if required_version(tag) <= required_version(base):
            raise RuntimeError("draft is older than the latest release")
        for release in known:
            later = re.fullmatch(
                r"Release commit: ([0-9a-f]{40})", release.get("body") or ""
            )
            if (
                release["draft"]
                and later
                and required_version(release["tag_name"]) > required_version(tag)
                and run(
                    "git",
                    "merge-base",
                    "--is-ancestor",
                    target,
                    later.group(1),
                    check=False,
                ).returncode
                == 0
            ):
                raise RuntimeError("draft was superseded by a newer release")
    else:
        command: list[str] = [
            sys.executable,
            ".github/scripts/release_plan.py",
            "--base",
            base,
            "--target",
            target,
        ]
        for release in known:
            command.extend(["--reserved", release["tag_name"]])
        for existing in run("git", "tag", "--list", "v*").stdout.splitlines():
            if version(existing):
                command.extend(["--reserved", existing])
        tag = "v" + json.loads(run(*command).stdout)["version"]
        draft = json.loads(
            run(
                "gh",
                "api",
                "--method",
                "POST",
                f"repos/{repository}/releases",
                "--raw-field",
                f"tag_name={tag}",
                "--raw-field",
                f"target_commitish={target}",
                "--raw-field",
                f"name={tag}",
                "--raw-field",
                f"body={marker}",
                "--field",
                "draft=true",
            ).stdout
        )

    if (
        draft.get("tag_name") != tag
        or draft.get("body") != marker
        or draft.get("draft") is not True
    ):
        raise RuntimeError("GitHub returned an unexpected release draft")
    assets = {asset["name"] for asset in draft["assets"]}
    images = {}
    with tempfile.TemporaryDirectory() as temporary:
        for name, (image_name, context, dockerfile) in IMAGES.items():
            image = f"{owner}/{image_name}"
            image_tag = f"{image}:{tag[1:]}"
            receipt = Path(temporary) / f"{name}.json"
            if receipt.name in assets:
                run(
                    "gh",
                    "release",
                    "download",
                    tag,
                    "--pattern",
                    receipt.name,
                    "--dir",
                    temporary,
                )
                record = json.loads(receipt.read_text())
                if (
                    record.get("commit") != target
                    or record.get("image") != image
                    or not DIGEST.fullmatch(record.get("digest", ""))
                ):
                    raise RuntimeError(f"invalid image receipt: {name}")
                run(
                    "docker",
                    "buildx",
                    "imagetools",
                    "inspect",
                    f"{image}@{record['digest']}",
                )
            else:
                existing = run(
                    "docker", "buildx", "imagetools", "inspect", image_tag, check=False
                )
                if existing.returncode == 0:
                    raise RuntimeError(
                        f"{image_tag} exists without a recorded digest; manual recovery required"
                    )
                if "not found" not in existing.stderr.lower():
                    raise RuntimeError(
                        f"cannot verify that {image_tag} is unused: {existing.stderr}"
                    )
                metadata = Path(temporary) / f"{name}-build.json"
                command = [
                    "docker",
                    "buildx",
                    "build",
                    "--platform",
                    "linux/amd64",
                    "--push",
                    "--tag",
                    image_tag,
                    "--file",
                    dockerfile,
                    "--metadata-file",
                    str(metadata),
                    "--build-context",
                    "scraper_contract=./apps/scraper/openapi",
                    "--build-context",
                    "server_contract=./apps/server/src/RestApi",
                ]
                if name == "client":
                    command.extend(["--build-arg", "NEXT_PUBLIC_REST_API_URL=/api/v1"])
                run(*command, context)
                digest = json.loads(metadata.read_text())["containerimage.digest"]
                if not DIGEST.fullmatch(digest):
                    raise RuntimeError(f"invalid build digest for {name}")
                record = {"commit": target, "image": image, "digest": digest}
                receipt.write_text(json.dumps(record))
                run("gh", "release", "upload", tag, str(receipt))
            images[name] = f"{image}@{record['digest']}"
        job = Path("apps/server/jobs/migrate.yaml")
        if job.name in assets:
            run(
                "gh",
                "release",
                "download",
                tag,
                "--pattern",
                job.name,
                "--dir",
                temporary,
            )
            if (Path(temporary) / job.name).read_bytes() != job.read_bytes():
                raise RuntimeError(
                    "existing migrate.yaml does not match the release commit"
                )
        else:
            run("gh", "release", "upload", tag, str(job))
        manifest = Path(temporary) / "manifest.json"
        expected: dict[str, object] = {
            "version": tag[1:],
            "commit": target,
            "images": images,
        }
        if manifest.name in assets:
            run(
                "gh",
                "release",
                "download",
                tag,
                "--pattern",
                manifest.name,
                "--dir",
                temporary,
            )
            if json.loads(manifest.read_text()) != expected:
                raise RuntimeError("existing manifest does not match image receipts")
        else:
            manifest.write_text(json.dumps(expected, indent=2) + "\n")
            run("gh", "release", "upload", tag, str(manifest))
    run("gh", "release", "edit", tag, "--draft=false")


if __name__ == "__main__":
    main()
