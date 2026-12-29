#!/usr/bin/env python3
"""Pull and deploy complete Metaspesa releases from the K3s host."""

import argparse
import json
import os
import sqlite3
import subprocess
import sys
from contextlib import closing
from pathlib import Path
from typing import Any, cast
from urllib.error import HTTPError
from urllib.request import Request, urlopen

from deployment import (
    SCRAPE_CONFIG,
    State,
    configure_scrape,
    deploy,
    job_conditions,
    kubectl,
    verify_release_browser,
    wait_for_rollouts,
    write_json,
)
from release_images import VERSION, Manifest, read_manifest, version_key

REPOSITORY = "EngineersWillingToDoAnything/Metaspesa"
API = f"https://api.github.com/repos/{REPOSITORY}/releases"
STATE = Path("/var/lib/metaspesa-release-pull")
ASSETS = ("manifest.json", "migrate.yaml", SCRAPE_CONFIG)


def fetch(url: str) -> str:
    request = Request(url, headers={"User-Agent": "metaspesa-image-pull"})
    with urlopen(request, timeout=30) as response:
        return response.read().decode("utf-8")


def releases() -> list[tuple[str, str]]:
    candidates: list[tuple[str, str]] = []
    page = 1
    while True:
        response: object = json.loads(fetch(f"{API}?per_page=100&page={page}"))
        if not isinstance(response, list):
            raise ValueError("Invalid GitHub releases response")
        items = cast(list[dict[str, Any]], response)
        for release in items:
            tag = release.get("tag_name")
            if (
                not isinstance(tag, str)
                or not tag.startswith("v")
                or not VERSION.fullmatch(tag[1:])
                or release.get("immutable") is not True
                or release.get("draft")
                or release.get("prerelease")
            ):
                continue
            base = f"https://github.com/{REPOSITORY}/releases/download/{tag}"
            assets = cast(list[dict[str, Any]], release.get("assets", []))
            if all(
                [
                    (asset.get("state"), asset.get("browser_download_url"))
                    for asset in assets
                    if asset.get("name") == name
                ]
                == [("uploaded", f"{base}/{name}")]
                for name in ASSETS
            ):
                candidates.append((tag[1:], base))
        if len(items) < 100:
            return sorted(
                candidates,
                key=lambda candidate: version_key(candidate[0]),
                reverse=True,
            )
        page += 1


def pull(
    active: str, selected: str | None, rejected: str | None
) -> tuple[Manifest, str, str] | None:
    for version, base in releases():
        if selected is not None and version != selected:
            continue
        if version_key(version) <= version_key(active):
            break
        if (
            rejected is not None
            and selected is None
            and version_key(version) <= version_key(rejected)
        ):
            print(f"v{rejected} was already rolled back. Waiting for a newer release.")
            return None
        try:
            manifest = read_manifest(json.loads(fetch(f"{base}/manifest.json")))
            config = fetch(f"{base}/migrate.yaml")
            scrape = fetch(f"{base}/{SCRAPE_CONFIG}")
            if (
                manifest["version"] != version
                or not config.strip()
                or not scrape.strip()
            ):
                raise ValueError("Release assets do not match the release contract")
        except (TypeError, ValueError) as error:
            print(f"Skipping incomplete v{version}: {error}", file=sys.stderr)
            continue
        except HTTPError as error:
            if error.code == 404:
                print(f"Skipping v{version} with a missing asset.", file=sys.stderr)
                continue
            raise
        for image in manifest["images"].values():
            subprocess.run(["k3s", "crictl", "pull", image], check=True, timeout=300)
        write_json(
            STATE / f"v{version}.json",
            {"manifest": manifest, "migrate.yaml": config, SCRAPE_CONFIG: scrape},
        )
        return manifest, config, scrape
    if selected is not None:
        raise ValueError(f"No complete release v{selected} newer than v{active}")
    print(f"No complete release newer than v{active}.")
    return None


def run(options: argparse.Namespace) -> None:
    path = STATE / "deployment.json"
    if options.adopt is not None:
        if path.exists():
            raise ValueError("A release is already recorded")
        manifest = read_manifest(json.loads(options.adopt.read_text(encoding="utf-8")))
        wait_for_rollouts(manifest)
        scrape_file = options.adopt.with_name(SCRAPE_CONFIG)
        if scrape_file.is_file():
            scrape = scrape_file.read_text(encoding="utf-8")
            configure_scrape(manifest, scrape)
            write_json(
                STATE / f"v{manifest['version']}.json",
                {"manifest": manifest, SCRAPE_CONFIG: scrape},
            )
        write_json(
            path, State(active=manifest, previous=None, attempt=None, rejected=None)
        )
        print(f"Recorded verified bootstrap release v{manifest['version']}.")
        return
    if not path.exists():
        raise ValueError(
            "Use --adopt with the running bootstrap release manifest first"
        )
    state = cast(State, json.loads(path.read_text(encoding="utf-8")))
    attempt = state["attempt"]
    if options.resolve is not None:
        if attempt is None:
            raise ValueError("There is no interrupted deployment to resolve")
        conditions = job_conditions(attempt["job"])
        if conditions is not None and conditions.isdisjoint({"Complete", "Failed"}):
            raise RuntimeError(f"Migration job/{attempt['job']} is still running.")
        active = state["active"]
        target = attempt["target"]
        if options.resolve == f"v{target['version']}":
            wait_for_rollouts(target)
            if not attempt.get("browser_verified"):
                verify_release_browser(path, attempt["job"], "candidate")
                attempt.update(stage="configuring ingestion", browser_verified=True)
                write_json(path, state)
            restore_scrape(target)
            state.update(active=target, previous=active, attempt=None, rejected=None)
        elif options.resolve == f"v{active['version']}":
            wait_for_rollouts(active)
            verify_release_browser(path, attempt["job"], "recovery")
            if attempt["stage"] == "configuring ingestion":
                restore_scrape(active)
            state.update(attempt=None, rejected=target["version"])
        else:
            raise ValueError(
                "Resolve with the verified active or attempted release tag"
            )
        write_json(path, state)
        print(f"Recorded operator resolution {options.resolve}.")
        return
    if attempt is not None:
        raise RuntimeError(
            f"Operator review required for v{attempt['target']['version']} "
            f"({attempt['stage']}, job/{attempt['job']})."
        )
    selected = None
    if options.maintenance is not None:
        tag = cast(str, options.maintenance)
        if not tag.startswith("v") or not VERSION.fullmatch(tag[1:]):
            raise ValueError("Expected a release tag in the form vX.Y.Z")
        selected = tag[1:]
    release = pull(state["active"]["version"], selected, state["rejected"])
    if release is not None:
        deploy(path, state, *release, maintenance=selected is not None)


def restore_scrape(manifest: Manifest) -> None:
    bundle = STATE / f"v{manifest['version']}.json"
    if bundle.is_file():
        config = json.loads(bundle.read_text(encoding="utf-8")).get(SCRAPE_CONFIG)
        if isinstance(config, str) and config.strip():
            configure_scrape(manifest, config)
            return
    # Older releases have no scrape template. Keep the Jobs for diagnosis.
    kubectl(
        "delete",
        "cronjob/scrape-mercadona",
        "--ignore-not-found",
        "--cascade=orphan",
    )


def main(argv: list[str] | None = None) -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    commands = parser.add_mutually_exclusive_group()
    commands.add_argument("--adopt", type=Path, metavar="MANIFEST")
    commands.add_argument("--maintenance", metavar="TAG")
    commands.add_argument("--resolve", metavar="TAG")
    options = parser.parse_args(argv)
    STATE.mkdir(mode=0o700, parents=True, exist_ok=True)
    # Hold a kernel-backed lock across both pull and rollout, including manual
    # operations. The separate database leaves the recovery record writable.
    with closing(sqlite3.connect(STATE / "deployment-lock.sqlite", timeout=0)) as lock:
        try:
            lock.execute("BEGIN EXCLUSIVE")
        except sqlite3.OperationalError as error:
            if error.sqlite_errorcode != sqlite3.SQLITE_BUSY:
                raise
            print("A Metaspesa deployment operation is already running.")
            return
        run(options)


if __name__ == "__main__":
    try:
        main()
    except (
        OSError,
        TypeError,
        ValueError,
        RuntimeError,
        sqlite3.Error,
        subprocess.SubprocessError,
    ) as error:
        priority = "<3>" if "JOURNAL_STREAM" in os.environ else ""
        print(f"{priority}Release deployment failed: {error}", file=sys.stderr)
        sys.exit(1)
