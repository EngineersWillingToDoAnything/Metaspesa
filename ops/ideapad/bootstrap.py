"""First installation only. Run locally on the IdeaPad as root."""

import json
import re
import secrets
import subprocess
import sys
from pathlib import Path
from string import Template

ROOT = Path(__file__).parent / "k3s"


def kubectl(*args: str, data: str = "") -> None:
    subprocess.run(
        ["k3s", "kubectl", "-n", "metaspesa", *args], input=data, text=True, check=True
    )


def install(release: Path, origin: str) -> None:
    if not re.fullmatch(r"https://[a-z0-9-]+[.][a-z0-9-]+[.]ts[.]net", origin):
        raise ValueError("Expected the Tailscale HTTPS origin without a trailing slash")
    images: dict[str, str] = json.loads((release / "manifest.json").read_text())[
        "images"
    ]
    for service, repo in (
        ("server", "rest_api"),
        ("client", "client"),
        ("scraper", "scraper"),
        ("console", "console"),
    ):
        if not re.fullmatch(
            f"gianluisdiana/metaspesa_{repo}@sha256:[a-f0-9]{{64}}", images[service]
        ):
            raise ValueError(f"Expected a pinned {service} image")

    migration = (release / "migrate.yaml").read_text()
    if not migration.strip():
        raise ValueError("Empty migration configuration")

    def create(file: str) -> None:
        template = Template((ROOT / file).read_text())
        kubectl("create", "-f", "-", data=template.substitute(images, origin=origin))

    # Refuse to overwrite an existing installation or rotate its credentials.
    kubectl("create", "namespace", "metaspesa")
    password = secrets.token_hex(32)
    kubectl(
        "create",
        "-f",
        "-",
        data=json.dumps(
            {
                "apiVersion": "v1",
                "kind": "Secret",
                "metadata": {"name": "runtime"},
                "stringData": {
                    "password": password,
                    "connection": f"Host=db;Database=metaspesa;Username=metaspesa;Password={password}",
                    "jwt_secret_key": secrets.token_hex(64),
                    "scraper": secrets.token_hex(32),
                },
            }
        ),
    )
    create("database.yaml")
    kubectl("rollout", "status", "deployment/db", "--timeout=10m")
    kubectl(
        "create",
        "-f",
        "-",
        data=json.dumps(
            {
                "apiVersion": "v1",
                "kind": "ConfigMap",
                "metadata": {"name": "migration"},
                "immutable": True,
                "data": {"migrate.yaml": migration},
            }
        ),
    )
    create("migration.yaml")
    kubectl("wait", "--for=condition=complete", "job/migrate", "--timeout=10m")
    create("application.yaml")
    for service in ("scraper", "server", "client"):
        kubectl("rollout", "status", f"deployment/{service}", "--timeout=10m")
    create("proxy.yaml")
    kubectl("rollout", "status", "deployment/proxy", "--timeout=5m")


if __name__ == "__main__":
    install(Path(sys.argv[1]), sys.argv[2])
