import json
import os
import runpy
import sqlite3
import subprocess
import tempfile
import time
import unittest
from contextlib import closing
from pathlib import Path
from types import SimpleNamespace
from typing import Any
from unittest.mock import patch

from release_images import IMAGES

SCRIPT = Path(__file__).with_name("pull-release.py")
CONFIG = "version: 1\nuseCase: migrate\nparams: {}\n"
SCRAPE = (
    "version: 1\nuseCase: scrape\nparams: {market: Mercadona, postalCode: '38320'}\n"
)
TABLE = '"__EFMigrationsHistory"'
ORIGIN = "https://ideapad.example.ts.net"
REAL_RUN = subprocess.run
RELEASE_URL = (
    "https://github.com/EngineersWillingToDoAnything/Metaspesa/releases/download"
)
MANIFEST: dict[str, Any] = {
    "version": "0.1.1",
    "commit": "1" * 40,
    "images": {
        name: f"{repository}@sha256:{'a' * 64}" for name, repository in IMAGES.items()
    },
}


class DeploymentTests(unittest.TestCase):
    postgres = ""

    @classmethod
    def setUpClass(cls) -> None:
        if os.environ.get("METASPESA_TEST_POSTGRES") != "1":
            return
        cls.postgres = subprocess.check_output(
            [
                "docker",
                "run",
                "--rm",
                "-d",
                "-e",
                "POSTGRES_HOST_AUTH_METHOD=trust",
                "postgres:18-alpine",
            ],
            text=True,
        ).strip()
        cls.addClassCleanup(REAL_RUN, ["docker", "stop", cls.postgres], check=True)
        deadline = time.monotonic() + 60
        while REAL_RUN(
            ["docker", "exec", cls.postgres, "pg_isready", "-h", "127.0.0.1"],
            capture_output=True,
        ).returncode:
            if time.monotonic() >= deadline:
                raise RuntimeError("Disposable PostgreSQL did not start")
            time.sleep(1)

    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        self.root = Path(directory.name)
        self.main: Any = runpy.run_path(str(SCRIPT))["main"]
        self.images: dict[str, str] = MANIFEST["images"].copy()
        self.configs: dict[str, str] = {}
        self.jobs: dict[str, str] = {}
        self.metadata: list[dict[str, Any]] = []
        self.assets: dict[str, str] = {}
        self.events: list[str] = []
        self.pending: list[str] = []
        self.bad_images: set[str] = set()
        self.fail_migration = False
        self.fail_browser: set[str] = set()
        self.fail_recovery_history = False
        self.api_origin = ORIGIN
        self.fail_pull = False
        self.fail_cron_apply = False
        self.create_temporary_list_during_drain = False
        self.replicas = 1
        self.connection = sqlite3.connect(":memory:")
        self.addCleanup(self.connection.close)
        if self.postgres:
            self.sql("CREATE SCHEMA IF NOT EXISTS shopping;")
        else:
            self.connection.execute("ATTACH DATABASE ':memory:' AS shopping")
        self.sql(
            "DROP TABLE IF EXISTS shopping.shopping_lists;"
            " CREATE TABLE shopping.shopping_lists ("
            "name text, is_temporary boolean NOT NULL, deleted_at text);"
            " INSERT INTO shopping.shopping_lists VALUES ('Groceries', false, NULL);"
        )
        self.sql(
            f'DROP TABLE IF EXISTS {TABLE}; CREATE TABLE {TABLE} ("MigrationId" text PRIMARY KEY, "ProductVersion" text);'
            f" INSERT INTO {TABLE} VALUES ('001_initial', '1');"
        )
        self.enterContext(
            patch.dict(self.main.__globals__, {"STATE": self.root, "fetch": self.fetch})
        )
        self.enterContext(patch("subprocess.run", self.command))
        self.enterContext(patch("deployment.HTTPConnection", self.http))
        (self.root / "browser-gate.json").write_text(
            json.dumps(
                {
                    "origin": ORIGIN,
                    "username": "release-shopper",
                    "password": "test-password",
                    "query": "Milk",
                    "productFormatId": "a5bcdfda-3fef-4efb-901d-bc401737a0fd",
                }
            ),
            encoding="utf-8",
        )
        clock = iter(range(0, 100000, 61))
        self.enterContext(patch("deployment.time.monotonic", lambda: next(clock)))
        self.enterContext(patch("deployment.time.sleep"))

    def sql(self, sql: str) -> str:
        if self.postgres:
            return REAL_RUN(
                [
                    "docker",
                    "exec",
                    self.postgres,
                    "psql",
                    "-XAt",
                    "-v",
                    "ON_ERROR_STOP=1",
                    "-U",
                    "postgres",
                    "-c",
                    sql,
                ],
                check=True,
                capture_output=True,
                text=True,
            ).stdout
        if "FROM information_schema.columns" in sql:
            columns = self.connection.execute(
                "PRAGMA shopping.table_info(shopping_lists)"
            )
            return f"{sum(column[1] == 'is_temporary' for column in columns)}\n"
        if sql.startswith("SELECT"):
            return "".join(
                "|".join(map(str, row)) + "\n"
                for row in self.connection.execute(sql.replace("public.", ""))
            )
        self.connection.executescript(sql)
        return ""

    def fetch(self, url: str) -> str:
        if "/releases?" in url:
            return json.dumps(self.metadata)
        return self.assets[url]

    def publish(
        self, version: str, *, requires_named_shopping_lists: bool = False
    ) -> dict[str, Any]:
        base = f"{RELEASE_URL}/v{version}"
        digit = hex(int(version.split(".")[-1]))[-1]
        manifest = {
            **MANIFEST,
            "version": version,
            "images": {
                name: image.replace("a" * 64, digit * 64)
                for name, image in MANIFEST["images"].items()
            },
        }
        if requires_named_shopping_lists:
            manifest["requires_named_shopping_lists"] = True
        self.metadata.append(
            {
                "immutable": True,
                "tag_name": f"v{version}",
                "assets": [
                    {
                        "name": name,
                        "state": "uploaded",
                        "browser_download_url": f"{base}/{name}",
                    }
                    for name in (
                        "manifest.json",
                        "migrate.yaml",
                        "scrape-mercadona.yaml",
                    )
                ],
            }
        )
        self.assets[f"{base}/manifest.json"] = json.dumps(manifest)
        self.assets[f"{base}/migrate.yaml"] = CONFIG
        self.assets[f"{base}/scrape-mercadona.yaml"] = SCRAPE
        return manifest

    def command(
        self, args: list[str], **kwargs: Any
    ) -> subprocess.CompletedProcess[str]:
        if args[3:5] == ["runuser", "-u"]:
            phase = kwargs["env"]["METASPESA_BROWSER_PHASE"]
            self.events.append(f"browser {phase}")
            if phase != "capture":
                recorded = self.state()
                self.assertNotEqual(recorded["active"], recorded["attempt"]["target"])
                self.assertNotEqual(
                    recorded["rejected"], recorded["attempt"]["target"]["version"]
                )
            self.assertEqual(
                kwargs["env"]["METASPESA_BROWSER_ORIGIN"],
                ORIGIN,
            )
            if phase in self.fail_browser:
                raise subprocess.CalledProcessError(1, args)
            return subprocess.CompletedProcess(args, 0, "")
        if args[:3] == ["k3s", "crictl", "pull"]:
            self.events.append(f"pull {args[-1]}")
            if self.fail_pull:
                raise subprocess.CalledProcessError(1, args)
            return subprocess.CompletedProcess(args, 0, "")
        verb, resource, *rest = args[4:]
        output = ""
        match (verb, resource):
            case ("get", "deployment"):
                name = rest[0]
                output = json.dumps(
                    {
                        "spec": {
                            "replicas": self.replicas if name == "server" else 1,
                            "template": {
                                "spec": {
                                    "containers": [
                                        {
                                            "name": name,
                                            "image": self.images[name],
                                            "env": [
                                                {
                                                    "name": "BrowserSecurity__AllowedOrigins__0",
                                                    "value": self.api_origin,
                                                }
                                            ],
                                        }
                                    ]
                                }
                            },
                        }
                    }
                )
            case ("exec", "deployment/db"):
                sql = rest[-1]
                if (
                    TABLE in sql
                    and self.fail_recovery_history
                    and "browser candidate" in self.events
                ):
                    raise subprocess.CalledProcessError(1, args)
                if "shopping.shopping_lists" in sql and "count(" in sql.lower():
                    self.events.append("count temporary lists")
                try:
                    output = self.sql(sql)
                except sqlite3.Error as error:
                    raise subprocess.CalledProcessError(1, args) from error
            case ("create", "-f"):
                data = kwargs["input"]
                if data.startswith("{"):
                    config = json.loads(data)
                    self.configs[config["metadata"]["name"]] = config["data"][
                        "migrate.yaml"
                    ]
                else:
                    job = data.split("metadata: {name: ", 1)[1].split("}", 1)[0]
                    config_name = data.split("configMap: {name: ", 1)[1].split("}", 1)[
                        0
                    ]
                    self.events.append(data)
                    self.assertEqual(self.configs[config_name], CONFIG)
                    for migration in self.pending:
                        self.sql(
                            f"INSERT INTO {TABLE} VALUES ('{migration}', '1') ON CONFLICT DO NOTHING;"
                        )
                    self.jobs[job] = "Complete"
                    if self.fail_migration:
                        with self.assertRaises(
                            (sqlite3.Error, subprocess.CalledProcessError)
                        ):
                            self.sql(
                                f"INSERT INTO {TABLE} VALUES ('001_initial', '1');"
                            )
                        self.jobs[job] = "Failed"
            case ("get", "job"):
                self.events.append(f"migration {self.jobs[rest[0]]}")
                output = json.dumps(
                    {
                        "status": {
                            "conditions": [
                                {"type": self.jobs[rest[0]], "status": "True"}
                            ]
                        }
                    }
                )
            case ("set", "image"):
                name, image = rest[-1].split("=", 1)
                self.events.append(f"switch {name}")
                self.images[name] = image
            case ("patch", "deployment/server"):
                (container,) = json.loads(rest[-1])["spec"]["template"]["spec"][
                    "containers"
                ]
                self.assertEqual(container["name"], "server")
                self.assertEqual(
                    container["readinessProbe"],
                    {
                        "$patch": "replace",
                        "tcpSocket": {"port": 8080},
                        "timeoutSeconds": 5,
                    },
                )
                self.events.append("switch server")
                self.images["server"] = container["image"]
            case ("scale", "deployment/server"):
                self.replicas = int(rest[0].split("=")[1])
                self.events.append(f"scale {self.replicas}")
                if self.replicas == 0 and self.create_temporary_list_during_drain:
                    self.sql(
                        "INSERT INTO shopping.shopping_lists VALUES (NULL, true, NULL);"
                    )
            case ("get", "pods"):
                output = '{"items":[]}'
            case ("apply", "-f"):
                self.events.append(kwargs["input"])
                if self.fail_cron_apply and "kind: CronJob" in kwargs["input"]:
                    raise subprocess.TimeoutExpired(args, 330)
            case ("delete", "cronjob/scrape-mercadona"):
                self.events.append(" ".join([verb, resource, *rest]))
            case ("rollout", "status"):
                pass
            case _:
                self.fail(f"Unexpected command: {args}")
        return subprocess.CompletedProcess(args, 0, output)

    def http(self, host: str, port: int, timeout: int) -> "DeploymentTests":
        self.assertEqual((host, port), ("127.0.0.1", 8089))
        return self

    def request(self, method: str, path: str) -> None:
        self.events.append(f"{method} {path}")

    def getresponse(self) -> SimpleNamespace:
        if self.events[-1] == "GET /":
            return SimpleNamespace(status=307)
        if self.images["server"] in self.bad_images:
            return SimpleNamespace(status=503)
        if (
            self.events[-1] == "GET /api/v1/markets"
            and self.images["server"] != MANIFEST["images"]["server"]
        ):
            return SimpleNamespace(status=401)
        return SimpleNamespace(status=200)

    def close(self) -> None:
        pass

    def state(self) -> dict[str, Any]:
        return json.loads((self.root / "deployment.json").read_text())

    def adopt(self) -> None:
        manifest = self.root / "bootstrap.json"
        manifest.write_text(json.dumps(MANIFEST), encoding="utf-8")
        self.main(["--adopt", str(manifest)])
        self.events.clear()

    def test_poller_requires_a_verified_bootstrap_manifest(self) -> None:
        with self.assertRaisesRegex(ValueError, "adopt"):
            self.main([])
        self.assertEqual(self.events, [])

    def test_named_creation_waits_for_legacy_rollback_retirement(self) -> None:
        self.adopt()
        self.publish("0.1.3", requires_named_shopping_lists=True)
        original_state = self.state()

        with self.assertRaisesRegex(RuntimeError, "legacy.*rollback"):
            self.main([])

        (self.root / "named-list-rollback-floor").write_text("v0.1.2\n")
        with self.assertRaisesRegex(
            RuntimeError, "rollback target v0.1.1 predates v0.1.2"
        ):
            self.main([])

        self.assertEqual(self.state(), original_state)
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(self.jobs, {})
        self.assertNotIn("count temporary lists", self.events)

    def test_zero_active_temporary_lists_allows_release_switch(self) -> None:
        self.adopt()
        target = self.publish("0.1.2")

        self.main([])

        count = self.events.index("count temporary lists")
        migration_job = next(
            index for index, event in enumerate(self.events) if "kind: Job" in event
        )
        first_switch = next(
            index
            for index, event in enumerate(self.events)
            if event.startswith("switch ")
        )
        self.assertLess(count, migration_job)
        self.assertLess(count, first_switch)
        self.assertEqual(self.state()["active"], target)

    def test_active_temporary_lists_hold_release_until_they_are_named(self) -> None:
        self.adopt()
        (self.root / "named-list-rollback-floor").write_text("v0.1.1\n")
        target = self.publish("0.1.2", requires_named_shopping_lists=True)
        self.sql("INSERT INTO shopping.shopping_lists VALUES (NULL, true, NULL);")
        original_state = self.state()

        with self.assertRaisesRegex(RuntimeError, "active temporary list count is 1"):
            self.main([])

        self.assertEqual(self.state(), original_state)
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(self.jobs, {})
        self.assertEqual(
            self.sql(
                "SELECT count(*) FROM shopping.shopping_lists WHERE is_temporary"
            ).strip(),
            "1",
        )
        self.sql(
            "UPDATE shopping.shopping_lists"
            " SET name = 'Weekly shop', is_temporary = false WHERE is_temporary;"
        )
        with self.assertRaisesRegex(RuntimeError, "requires planned maintenance"):
            self.main([])
        self.assertEqual(self.state(), original_state)
        self.assertEqual(self.jobs, {})
        self.main(["--maintenance", "v0.1.2"])
        self.assertEqual(self.state()["active"], target)
        drain = self.events.index("scale 0")
        migration = self.events.index("migration Complete")
        self.assertIn("count temporary lists", self.events[drain:migration])
        self.assertLess(
            self.events.index("switch client"), self.events.index("scale 1")
        )

    def test_temporary_list_created_during_drain_restores_the_serving_api(self) -> None:
        self.adopt()
        (self.root / "named-list-rollback-floor").write_text("v0.1.1\n")
        self.publish("0.1.2", requires_named_shopping_lists=True)
        self.create_temporary_list_during_drain = True
        original_state = self.state()

        with self.assertRaisesRegex(RuntimeError, "active temporary list count is 1"):
            self.main(["--maintenance", "v0.1.2"])

        self.assertEqual(self.state(), original_state)
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(self.replicas, 1)
        self.assertEqual(self.jobs, {})
        self.assertEqual(
            self.sql(
                "SELECT count(*) FROM shopping.shopping_lists WHERE is_temporary"
            ).strip(),
            "1",
        )

    def test_failed_temporary_list_check_leaves_current_release_serving(self) -> None:
        self.adopt()
        (self.root / "named-list-rollback-floor").write_text("v0.1.1\n")
        self.publish("0.1.2", requires_named_shopping_lists=True)
        self.sql("DROP TABLE shopping.shopping_lists;")
        original_state = self.state()

        with self.assertRaisesRegex(
            RuntimeError, "could not verify the active temporary list count"
        ):
            self.main(["--maintenance", "v0.1.2"])

        self.assertEqual(self.state(), original_state)
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(self.replicas, 1)
        self.assertEqual(self.jobs, {})

    def test_flagged_releases_deploy_automatically_after_column_removal(self) -> None:
        self.adopt()
        floor = self.root / "named-list-rollback-floor"
        floor.write_text("v0.1.1\n")
        self.sql("ALTER TABLE shopping.shopping_lists DROP COLUMN is_temporary;")
        self.publish("0.1.2", requires_named_shopping_lists=True)
        self.main([])
        floor.unlink()
        self.events.clear()

        target = self.publish("0.1.3", requires_named_shopping_lists=True)
        self.main([])

        self.assertIn("count temporary lists", self.events)
        self.assertEqual(self.state()["active"], target)
        self.assertNotIn("scale 0", self.events)

    def test_complete_release_skips_intermediate_release_and_accumulates_migrations(
        self,
    ) -> None:
        self.adopt()
        self.publish("0.1.2")
        newest = self.publish("0.1.3")
        self.publish("0.1.4")
        self.metadata[-1]["assets"].pop()
        self.publish("0.1.5")
        self.metadata[-1]["immutable"] = False
        self.publish("0.1.6")
        invalid = self.assets[f"{RELEASE_URL}/v0.1.6/manifest.json"].replace(
            "gianluisdiana/metaspesa_console@", "other-repo/console@"
        )
        self.assets[f"{RELEASE_URL}/v0.1.6/manifest.json"] = invalid
        incomplete = self.publish("0.1.7")
        incomplete.pop("images")
        self.assets[f"{RELEASE_URL}/v0.1.7/manifest.json"] = json.dumps(incomplete)
        self.pending = ["002_skipped", "003_target"]
        self.main([])
        self.assertEqual(self.images["server"], newest["images"]["server"])
        self.assertEqual(self.state()["previous"], MANIFEST)
        self.assertEqual(
            {
                event.removeprefix("pull ")
                for event in self.events
                if event.startswith("pull ")
            },
            set(newest["images"].values()),
        )
        job = next(event for event in self.events if "kind: Job" in event)
        self.assertIn(newest["images"]["console"], job)
        self.assertLess(
            self.events.index("migration Complete"), self.events.index("switch server")
        )
        self.assertIn("GET /api/v1/markets", self.events)
        self.assertEqual(
            self.sql(f'SELECT "MigrationId" FROM {TABLE} ORDER BY 1').splitlines(),
            ["001_initial", "002_skipped", "003_target"],
        )
        self.events.clear()
        self.main([])
        self.assertEqual(self.events, [])

    def test_failed_pull_leaves_active_manifest_and_workloads_untouched(self) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.fail_pull = True
        with self.assertRaises(subprocess.CalledProcessError):
            self.main([])
        self.assertEqual(self.state()["active"], MANIFEST)
        self.assertEqual(self.jobs, {})
        self.assertFalse((self.root / "v0.1.2.json").exists())

    def test_healthy_release_updates_schedule_with_its_console_and_configuration(
        self,
    ) -> None:
        self.adopt()
        target = self.publish("0.1.2")
        self.main([])
        health_check, browser_check, config, cron = self.events[-4:]
        self.assertEqual(health_check, "GET /api/v1/markets")
        self.assertEqual(browser_check, "browser candidate")
        self.assertLess(
            self.events.index("browser capture"),
            self.events.index("migration Complete"),
        )
        config_map = json.loads(config)
        self.assertEqual(config_map["data"]["scrape-mercadona.yaml"], SCRAPE)
        self.assertIn(config_map["metadata"]["name"], cron)
        self.assertIn(target["images"]["console"], cron)

    def test_migration_failure_blocks_later_polls_even_after_partial_progress(
        self,
    ) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.pending = ["002_committed_before_failure"]
        self.fail_migration = True
        with self.assertRaisesRegex(RuntimeError, "Migration did not complete"):
            self.main([])
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(self.jobs[self.state()["attempt"]["job"]], "Failed")
        self.assertIn(
            "002_committed_before_failure", self.sql(f"SELECT * FROM {TABLE}")
        )
        self.publish("0.1.3")
        with self.assertRaisesRegex(RuntimeError, "Operator review required"):
            self.main([])

    def test_health_failure_without_migration_restores_and_verifies_previous_images(
        self,
    ) -> None:
        self.adopt()
        self.bad_images.add(self.publish("0.1.2")["images"]["server"])
        with self.assertRaisesRegex(RuntimeError, "Restored and verified v0.1.1"):
            self.main([])
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(
            self.events[-3:],
            ["GET /auth/login", "GET /api/v1/markets", "browser recovery"],
        )
        self.assertEqual(self.state()["rejected"], "0.1.2")
        self.events.clear()
        self.main([])
        self.assertEqual(self.events, [])

    def test_browser_failure_after_migration_requires_operator_review(self) -> None:
        self.adopt()
        target = self.publish("0.1.2")
        self.fail_browser.add("candidate")
        self.pending = ["002_committed"]
        with self.assertRaisesRegex(RuntimeError, "migration history changed"):
            self.main([])
        self.assertEqual(
            {name: self.images[name] for name in ("server", "client", "scraper")},
            {name: target["images"][name] for name in ("server", "client", "scraper")},
        )
        self.assertEqual(self.state()["active"], MANIFEST)
        with self.assertRaisesRegex(RuntimeError, "Operator review required"):
            self.main([])
        self.fail_browser.clear()
        self.fail_cron_apply = True
        with self.assertRaises(subprocess.TimeoutExpired):
            self.main(["--resolve", "v0.1.2"])
        self.assertEqual(self.state()["active"], MANIFEST)
        self.fail_cron_apply = False
        self.events.clear()
        self.main(["--resolve", "v0.1.2"])
        self.assertNotIn("browser candidate", self.events)
        self.assertEqual(self.state()["active"], target)

    def test_failed_rollback_remains_blocked(self) -> None:
        self.adopt()
        target = self.publish("0.1.2")
        self.bad_images.update(
            (target["images"]["server"], MANIFEST["images"]["server"])
        )
        with self.assertRaisesRegex(RuntimeError, "health check failed"):
            self.main([])
        with self.assertRaisesRegex(RuntimeError, "restoring previous images"):
            self.main([])

    def test_browser_failure_rejects_candidate_only_after_https_recovery(self) -> None:
        self.adopt()
        self.publish("0.1.3")
        self.fail_browser.add("candidate")
        with self.assertRaisesRegex(RuntimeError, "Restored and verified v0.1.1"):
            self.main([])
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(
            self.events[-3:],
            ["GET /auth/login", "GET /api/v1/markets", "browser recovery"],
        )
        self.assertFalse(any("kind: CronJob" in event for event in self.events))
        self.assertEqual(self.state()["rejected"], "0.1.3")
        self.metadata.clear()
        self.publish("0.1.2")
        self.events.clear()
        self.main([])
        self.assertEqual(self.events, [])

    def test_unavailable_capture_leaves_the_serving_release_in_place(self) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.fail_browser.add("capture")
        with self.assertRaisesRegex(RuntimeError, "browser capture"):
            self.main([])
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(self.jobs, {})
        self.assertIsNone(self.state()["attempt"])

    def test_browser_gate_holds_when_the_origin_differs_from_the_serving_api(
        self,
    ) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.api_origin = "https://other.example.ts.net"
        with self.assertRaisesRegex(RuntimeError, "differs from the serving API"):
            self.main([])
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertEqual(self.jobs, {})
        self.assertNotIn("browser capture", self.events)
        self.assertIsNone(self.state()["attempt"])

    def test_failed_https_recovery_keeps_the_attempt_and_blocks_future_polls(
        self,
    ) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.fail_browser.update(("candidate", "recovery"))
        with self.assertRaisesRegex(RuntimeError, "browser recovery"):
            self.main([])
        self.assertEqual(self.images, MANIFEST["images"])
        self.assertIsNone(self.state()["rejected"])
        self.assertEqual(self.state()["attempt"]["stage"], "verifying restored browser")
        self.publish("0.1.3")
        with self.assertRaisesRegex(RuntimeError, "Operator review required"):
            self.main([])

    def test_unreadable_history_after_browser_failure_blocks_without_restoring(
        self,
    ) -> None:
        self.adopt()
        target = self.publish("0.1.2")
        self.fail_browser.add("candidate")
        self.fail_recovery_history = True
        with self.assertRaisesRegex(
            RuntimeError, "migration history could not be verified"
        ):
            self.main([])
        self.assertEqual(
            self.images, {**target["images"], "console": MANIFEST["images"]["console"]}
        )
        self.assertNotIn("browser recovery", self.events)
        self.assertIsNone(self.state()["rejected"])
        self.assertIsNotNone(self.state()["attempt"])

    def test_resolving_to_release_without_scrape_removes_attempted_template(
        self,
    ) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.fail_cron_apply = True
        with self.assertRaises(subprocess.TimeoutExpired):
            self.main([])

        self.images = MANIFEST["images"].copy()
        self.main(["--resolve", "v0.1.1"])

        self.assertIn(
            "delete cronjob/scrape-mercadona --ignore-not-found --cascade=orphan",
            self.events,
        )
        self.assertIsNone(self.state()["attempt"])

    def test_maintenance_stops_writes_before_migration_and_resumes_target_api(
        self,
    ) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.main(["--maintenance", "v0.1.2"])
        self.assertLess(
            self.events.index("scale 0"), self.events.index("migration Complete")
        )
        self.assertLess(
            self.events.index("switch server"), self.events.index("scale 1")
        )

    def test_operator_cannot_clear_recovery_while_the_job_is_still_running(
        self,
    ) -> None:
        self.adopt()
        self.publish("0.1.2")
        self.fail_migration = True
        with self.assertRaisesRegex(RuntimeError, "Migration did not complete"):
            self.main([])
        self.jobs[self.state()["attempt"]["job"]] = "Running"
        with self.assertRaisesRegex(RuntimeError, "is still running"):
            self.main(["--resolve", "v0.1.1"])
        self.assertIsNotNone(self.state()["attempt"])

    def test_second_poller_leaves_the_running_operation_alone(self) -> None:
        self.adopt()
        self.publish("0.1.2")
        with closing(sqlite3.connect(self.root / "deployment-lock.sqlite")) as other:
            other.execute("BEGIN EXCLUSIVE")
            self.main([])
        self.assertEqual(self.events, [])
