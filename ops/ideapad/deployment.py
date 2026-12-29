"""K3s rollout and recovery on the IdeaPad."""

import json
import os
import subprocess
import tempfile
import time
from http.client import HTTPConnection, HTTPException
from pathlib import Path
from string import Template
from typing import Any, NotRequired, TypedDict, cast
from uuid import uuid4

from browser_gate import BrowserPhase, verify_browser
from release_images import VERSION, Manifest, version_key

ROOT = Path(__file__).parent / "k3s"
WORKLOADS = ("scraper", "server", "client")
HISTORY_SQL = 'SELECT * FROM public."__EFMigrationsHistory" ORDER BY "MigrationId"'
TEMPORARY_LIST_COUNT_SQL = (
    "SELECT count(*) FROM shopping.shopping_lists "
    "WHERE is_temporary AND deleted_at IS NULL"
)
TEMPORARY_LIST_COLUMN_SQL = (
    "SELECT count(*) FROM information_schema.columns "
    "WHERE table_schema = 'shopping' AND table_name = 'shopping_lists' "
    "AND column_name = 'is_temporary'"
)
UNNAMED_LIST_COUNT_SQL = (
    "SELECT count(*) FROM shopping.shopping_lists "
    "WHERE name IS NULL AND deleted_at IS NULL"
)
SCRAPE_CONFIG = "scrape-mercadona.yaml"


class Attempt(TypedDict):
    target: Manifest
    job: str
    stage: str
    history_before: str | None
    history_after: str | None
    api_replicas: int
    browser_verified: NotRequired[bool]


class State(TypedDict):
    active: Manifest
    previous: Manifest | None
    attempt: Attempt | None
    rejected: str | None


def write_json(path: Path, data: object) -> None:
    temporary_file = tempfile.NamedTemporaryFile(
        mode="w", encoding="utf-8", dir=path.parent, delete=False
    )
    temporary = Path(temporary_file.name)
    try:
        with temporary_file as output:
            json.dump(data, output, indent=2)
            output.write("\n")
            output.flush()
            os.fsync(output.fileno())
        os.replace(temporary, path)
        if os.name == "posix":
            directory = os.open(path.parent, os.O_RDONLY)
            try:
                os.fsync(directory)
            finally:
                os.close(directory)
    finally:
        temporary.unlink(missing_ok=True)


def kubectl(*args: str, data: str = "") -> str:
    return subprocess.run(
        ["k3s", "kubectl", "-n", "metaspesa", *args],
        input=data,
        text=True,
        stdout=subprocess.PIPE,
        check=True,
        timeout=330,
    ).stdout


def query_database(sql: str) -> str:
    # psql runs in the database pod over its local socket. Keep credentials out
    # of argv and fail closed if the database cannot be queried.
    return kubectl(
        "exec",
        "deployment/db",
        "--",
        "psql",
        "-XAt",
        "-v",
        "ON_ERROR_STOP=1",
        "-U",
        "metaspesa",
        "-d",
        "metaspesa",
        "-c",
        sql,
    )


def history() -> str:
    try:
        result = query_database(HISTORY_SQL)
        if not result.strip():
            raise ValueError("the migration history is empty")
        return result
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        raise RuntimeError(
            "The migration history could not be verified. Operator review required."
        ) from error


def verify_named_list_rollback_target(
    state_path: Path, active_version: str, target_version: str
) -> None:
    floor_path = state_path.with_name("named-list-rollback-floor")
    try:
        floor = floor_path.read_text(encoding="utf-8").strip()
    except (OSError, UnicodeError) as error:
        raise RuntimeError(
            f"Cannot deploy v{target_version}: could not confirm legacy frontend "
            f"rollback retirement from {floor_path}: {error}"
        ) from error
    if not floor.startswith("v") or not VERSION.fullmatch(floor[1:]):
        raise RuntimeError(
            f"Cannot deploy v{target_version}: invalid legacy frontend rollback "
            f"retirement record in {floor_path}. Expected a release tag vX.Y.Z."
        )
    if version_key(active_version) < version_key(floor[1:]):
        raise RuntimeError(
            f"Cannot deploy v{target_version}: the current rollback target "
            f"v{active_version} predates {floor}, the first release approved "
            "after legacy frontend rollback retirement."
        )


def verify_no_active_temporary_lists(version: str) -> bool:
    try:
        legacy_column = query_database(TEMPORARY_LIST_COLUMN_SQL).strip()
        if legacy_column not in {"0", "1"}:
            raise ValueError("unexpected database schema output")
        has_legacy_column = legacy_column == "1"
        count = query_database(
            TEMPORARY_LIST_COUNT_SQL if has_legacy_column else UNNAMED_LIST_COUNT_SQL
        ).strip()
    except (OSError, ValueError, subprocess.SubprocessError) as error:
        raise RuntimeError(
            f"Cannot deploy v{version}: could not verify the active temporary list count: "
            f"{error}"
        ) from error
    if not (count.isascii() and count.isdecimal()):
        raise RuntimeError(
            f"Cannot deploy v{version}: could not verify the active temporary list count "
            "(unexpected database output)."
        )
    if count != "0":
        raise RuntimeError(
            f"Cannot deploy v{version}: active temporary list count is {count}. "
            "Name the temporary lists in the current release before retrying."
        )
    return has_legacy_column


def deployment(name: str) -> dict[str, Any]:
    return cast(
        dict[str, Any], json.loads(kubectl("get", "deployment", name, "-o", "json"))
    )


def verify_release_browser(path: Path, job: str, phase: BrowserPhase) -> None:
    containers = deployment("server")["spec"]["template"]["spec"]["containers"]
    origin = next(
        (
            setting.get("value")
            for container in containers
            if container["name"] == "server"
            for setting in container.get("env", [])
            if setting["name"] == "BrowserSecurity__AllowedOrigins__0"
        ),
        None,
    )
    if not isinstance(origin, str) or not origin:
        raise RuntimeError("The serving API has no configured private browser origin.")
    verify_browser(path, job, phase, origin)


def verify_images(manifest: Manifest) -> None:
    for name in WORKLOADS:
        containers = deployment(name)["spec"]["template"]["spec"]["containers"]
        if [item["image"] for item in containers if item["name"] == name] != [
            manifest["images"][name]
        ]:
            raise ValueError(f"{name} does not match release {manifest['version']}")


def check_health() -> None:
    deadline = time.monotonic() + 60
    while True:
        try:
            for path, expected_statuses in (
                ("/auth/login", (200,)),
                ("/api/v1/markets", (200, 401)),
            ):
                connection = HTTPConnection("127.0.0.1", 8089, timeout=5)
                try:
                    connection.request("GET", path)
                    status = connection.getresponse().status
                    if status not in expected_statuses:
                        raise RuntimeError(
                            f"Health check {path} returned HTTP {status}"
                        )
                finally:
                    connection.close()
            return
        except (OSError, HTTPException, RuntimeError) as error:
            if time.monotonic() >= deadline:
                raise RuntimeError(f"Web/API health check failed: {error}") from error
            time.sleep(2)


def wait_for_rollouts(manifest: Manifest) -> None:
    for name in WORKLOADS:
        kubectl("rollout", "status", f"deployment/{name}", "--timeout=5m")
    verify_images(manifest)
    check_health()


def migration_resources(
    console: str, config: str, job_name: str, config_name: str
) -> tuple[str, str]:
    config_map = json.dumps(
        {
            "apiVersion": "v1",
            "kind": "ConfigMap",
            "metadata": {"name": config_name},
            "immutable": True,
            "data": {"migrate.yaml": config},
        }
    )
    job = Template((ROOT / "migration.yaml").read_text(encoding="utf-8")).substitute(
        console=console, job=job_name, config=config_name
    )
    return config_map, job


def configure_scrape(manifest: Manifest, config: str) -> None:
    config_name = f"scrape-mercadona-{manifest['version'].replace('.', '-')}"
    config_map = json.dumps(
        {
            "apiVersion": "v1",
            "kind": "ConfigMap",
            "metadata": {"name": config_name},
            "immutable": True,
            "data": {SCRAPE_CONFIG: config},
        }
    )
    cron = Template((ROOT / SCRAPE_CONFIG).read_text(encoding="utf-8")).substitute(
        console=manifest["images"]["console"], config=config_name
    )
    # Existing Jobs keep their original immutable configuration.
    kubectl("apply", "-f", "-", data=config_map)
    kubectl("apply", "-f", "-", data=cron)


def job_conditions(name: str) -> set[str] | None:
    output = kubectl("get", "job", name, "--ignore-not-found", "-o", "json")
    if not output.strip():
        return None
    job = json.loads(output)
    return {
        entry["type"]
        for entry in job.get("status", {}).get("conditions", [])
        if entry["status"] == "True"
    }


def migrate(target: Manifest, config: str, name: str) -> None:
    for resource in migration_resources(
        target["images"]["console"], config, name, name
    ):
        kubectl("create", "-f", "-", data=resource)
    deadline = time.monotonic() + 600
    while True:
        conditions = job_conditions(name)
        if conditions is None:
            raise RuntimeError(
                f"Migration job/{name} disappeared. Operator review required."
            )
        if "Failed" in conditions:
            raise RuntimeError(
                f"Migration did not complete successfully. Inspect job/{name}."
            )
        if "Complete" in conditions:
            return
        if time.monotonic() >= deadline:
            raise RuntimeError(
                f"Timed out waiting for job/{name}. Operator review required."
            )
        time.sleep(2)


def scale_api(replicas: int) -> None:
    kubectl("scale", "deployment/server", f"--replicas={replicas}")


def pause_writes() -> None:
    scale_api(0)
    deadline = time.monotonic() + 120
    while True:
        pods = json.loads(kubectl("get", "pods", "-l", "app=server", "-o", "json"))
        if not pods["items"]:
            return
        if time.monotonic() >= deadline:
            raise RuntimeError("API pods did not stop for maintenance")
        time.sleep(2)


def switch_images(
    manifest: Manifest, resume_replicas: int | None, *, client_first: bool = False
) -> None:
    workloads = ("scraper", "client", "server") if client_first else WORKLOADS
    for name in workloads:
        if name == "server":
            # Existing installations may still probe the now-protected Market registry.
            container = {
                "name": name,
                "image": manifest["images"][name],
                "readinessProbe": {
                    "$patch": "replace",
                    "tcpSocket": {"port": 8080},
                    "timeoutSeconds": 5,
                },
            }
            patch = {"spec": {"template": {"spec": {"containers": [container]}}}}
            kubectl(
                "patch",
                "deployment/server",
                "--type=strategic",
                "-p",
                json.dumps(patch),
            )
        else:
            kubectl(
                "set",
                "image",
                f"deployment/{name}",
                f"{name}={manifest['images'][name]}",
            )
        if name == "server" and resume_replicas is not None:
            scale_api(resume_replicas)
        kubectl("rollout", "status", f"deployment/{name}", "--timeout=5m")
    verify_images(manifest)
    check_health()


def deploy(
    path: Path,
    state: State,
    target: Manifest,
    config: str,
    scrape: str,
    maintenance: bool,
) -> None:
    active = state["active"]
    if target.get("requires_named_shopping_lists") and not active.get(
        "requires_named_shopping_lists"
    ):
        verify_named_list_rollback_target(path, active["version"], target["version"])
    verify_images(active)
    replicas = int(deployment("server")["spec"]["replicas"])
    if replicas < 1:
        raise ValueError("Expected a serving API before deployment")
    has_legacy_column = verify_no_active_temporary_lists(target["version"])
    removes_temporary_column = (
        target.get("requires_named_shopping_lists", False) and has_legacy_column
    )
    if removes_temporary_column and not maintenance:
        raise RuntimeError(
            f"Cannot deploy v{target['version']}: removing the temporary list column "
            f"requires planned maintenance. Use --maintenance v{target['version']}."
        )
    name = f"migrate-{target['version'].replace('.', '-')}-{uuid4().hex[:8]}"
    verify_release_browser(path, name, "capture")
    attempt = Attempt(
        target=target,
        job=name,
        stage="reading migration history",
        history_before=None,
        history_after=None,
        api_replicas=replicas,
    )
    state["attempt"] = attempt
    write_json(path, state)
    before = history()
    attempt.update(stage="migration", history_before=before)
    write_json(path, state)
    if maintenance:
        pause_writes()
    if removes_temporary_column:
        try:
            verify_no_active_temporary_lists(target["version"])
        except RuntimeError:
            attempt["stage"] = "restoring API after preflight"
            write_json(path, state)
            scale_api(replicas)
            wait_for_rollouts(active)
            state["attempt"] = None
            write_json(path, state)
            raise
    migrate(target, config, name)
    attempt["stage"] = "reading post-migration history"
    write_json(path, state)
    attempt["history_after"] = history()
    attempt["stage"] = "rollout"
    write_json(path, state)
    resume_replicas = replicas if maintenance else None
    try:
        switch_images(target, resume_replicas, client_first=removes_temporary_column)
        attempt["stage"] = "verifying candidate browser"
        write_json(path, state)
        verify_release_browser(path, name, "candidate")
    except (RuntimeError, ValueError, OSError, subprocess.SubprocessError) as error:
        if before != attempt["history_after"] or before != history():
            raise RuntimeError(
                "Rollout failed after migration history changed. Operator review required."
            ) from error
        attempt["stage"] = "restoring previous images"
        write_json(path, state)
        switch_images(active, resume_replicas)
        attempt["stage"] = "verifying restored browser"
        write_json(path, state)
        verify_release_browser(path, name, "recovery")
        state["rejected"] = target["version"]
        state["attempt"] = None
        write_json(path, state)
        raise RuntimeError(
            f"Restored and verified v{active['version']}: {error}"
        ) from error

    attempt.update(stage="configuring ingestion", browser_verified=True)
    write_json(path, state)
    configure_scrape(target, scrape)
    state.update(active=target, previous=active, attempt=None, rejected=None)
    write_json(path, state)
    print(f"Deployed and verified v{target['version']}.")
