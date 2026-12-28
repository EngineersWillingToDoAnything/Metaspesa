"""Run the private HTTPS Playwright checks as the dedicated browser user."""

import json
import re
import subprocess
from pathlib import Path
from typing import Literal, cast
from uuid import UUID

RUNNER = Path(__file__).with_name("browser")
HOME = Path("/var/lib/metaspesa-release-browser")
BROWSER_USER = "metaspesa-browser"
SETTINGS = {
    "origin": "ORIGIN",
    "username": "USERNAME",
    "password": "PASSWORD",
    "query": "QUERY",
    "productFormatId": "FORMAT_ID",
}
BrowserPhase = Literal["capture", "candidate", "recovery"]


def verify_browser(
    state_path: Path, job: str, phase: BrowserPhase, origin: str
) -> None:
    config_path = state_path.with_name("browser-gate.json")
    try:
        body: object = json.loads(config_path.read_text(encoding="utf-8"))
        if not isinstance(body, dict):
            raise TypeError
        config = cast(dict[str, object], body)
        env = {
            "PATH": "/usr/local/bin:/usr/sbin:/usr/bin:/bin",
            "HOME": str(HOME),
            "PLAYWRIGHT_BROWSERS_PATH": str(RUNNER / "browsers"),
            "METASPESA_BROWSER_STATE": str(HOME / "capture.json"),
            "METASPESA_BROWSER_RESULTS": str(HOME / "test-results"),
            "METASPESA_BROWSER_PHASE": phase,
            "METASPESA_BROWSER_ATTEMPT": job,
        }
        for key, name in SETTINGS.items():
            value = config.get(key)
            if not isinstance(value, str) or not value.strip():
                raise ValueError
            env[f"METASPESA_BROWSER_{name}"] = (
                value if key == "password" else value.strip()
            )
        if not re.fullmatch(
            r"https://[a-z0-9-]+[.][a-z0-9-]+[.]ts[.]net",
            env["METASPESA_BROWSER_ORIGIN"],
        ):
            raise ValueError
        UUID(env["METASPESA_BROWSER_FORMAT_ID"])
    except (OSError, TypeError, ValueError):
        raise RuntimeError(
            f"Check the private browser gate settings in {config_path}."
        ) from None
    if env["METASPESA_BROWSER_ORIGIN"] != origin:
        raise RuntimeError(
            f"The private browser origin in {config_path} differs from the serving API."
        )

    log_path = state_path.with_name(f"browser-{job}.log")
    try:
        with log_path.open("a", encoding="utf-8") as log:
            print(f"\nPrivate HTTPS browser {phase}", file=log, flush=True)
            subprocess.run(
                [
                    "timeout",
                    "--kill-after=10s",
                    "300s",
                    "runuser",
                    "-u",
                    BROWSER_USER,
                    "--",
                    "node",
                    str(RUNNER / "node_modules/@playwright/test/cli.js"),
                    "test",
                    "--config",
                    str(RUNNER / "playwright.release.config.ts"),
                ],
                cwd=HOME,
                env=env,
                stdout=log,
                stderr=subprocess.STDOUT,
                check=True,
            )
    except (OSError, subprocess.SubprocessError) as error:
        raise RuntimeError(
            f"Private HTTPS browser {phase} failed. See {log_path}."
        ) from error
    print(f"Private HTTPS browser {phase} passed. See {log_path}.", flush=True)
