import json
import os
import runpy
import subprocess
import unittest
from pathlib import Path
from typing import Any
from unittest.mock import patch

SCRIPT = Path(__file__).with_name("publish_release.py")
TARGET = "a" * 40
REPOSITORIES = {
    "server": "metaspesa_rest_api",
    "console": "metaspesa_console",
    "client": "metaspesa_client",
    "scraper": "metaspesa_scraper",
}


class PublishReleaseTests(unittest.TestCase):
    def test_new_release_publishes_manifest_only_after_all_images(self):
        calls: list[list[str]] = []
        assets: dict[str, Any] = {}
        digests = {
            repo: "sha256:" + str(i) * 64
            for i, repo in enumerate(REPOSITORIES.values())
        }
        draft: dict[str, Any] = {
            "tag_name": "v0.1.1",
            "draft": True,
            "prerelease": False,
            "body": f"Release commit: {TARGET}",
            "assets": [],
        }

        def fake_run(
            command: list[str] | tuple[str, ...], **kwargs: Any
        ) -> subprocess.CompletedProcess[str]:
            command = list(command)
            calls.append(command)
            if command[:3] == ["gh", "api", "--paginate"]:
                return subprocess.CompletedProcess(command, 0, "[[]]", "")
            if command[:4] == ["gh", "api", "--method", "POST"]:
                return subprocess.CompletedProcess(command, 0, json.dumps(draft), "")
            if command[:2] == ["git", "rev-parse"]:
                return subprocess.CompletedProcess(command, 0, "b" * 40, "")
            if len(command) > 1 and command[1].endswith("release_plan.py"):
                return subprocess.CompletedProcess(
                    command, 0, '{"version":"0.1.1"}', ""
                )
            if command[:4] == ["docker", "buildx", "imagetools", "inspect"]:
                return subprocess.CompletedProcess(command, 1, "", "image not found")
            if command[:3] == ["docker", "buildx", "build"]:
                tag = command[command.index("--tag") + 1]
                digest = digests[
                    tag.removeprefix("gianluisdiana/").removesuffix(":0.1.1")
                ]
                Path(command[command.index("--metadata-file") + 1]).write_text(
                    json.dumps({"containerimage.digest": digest})
                )
            if command[:3] == ["gh", "release", "upload"]:
                path = Path(command[-1])
                assets[path.name] = (
                    path.read_bytes()
                    if path.suffix == ".yaml"
                    else json.loads(path.read_text())
                )
            return subprocess.CompletedProcess(command, 0, "", "")

        with (
            patch.dict(
                os.environ,
                {"RELEASE_COMMIT": TARGET, "GITHUB_REPOSITORY": "owner/repo"},
            ),
            patch("subprocess.run", side_effect=fake_run),
        ):
            runpy.run_path(str(SCRIPT), run_name="__main__")
        self.assertEqual(
            set(assets),
            {
                "server.json",
                "console.json",
                "migrate.yaml",
                "scrape-mercadona.yaml",
                "client.json",
                "scraper.json",
                "manifest.json",
            },
        )
        self.assertEqual(
            assets["migrate.yaml"], Path("apps/server/jobs/migrate.yaml").read_bytes()
        )
        self.assertEqual(
            assets["scrape-mercadona.yaml"],
            Path("apps/server/jobs/scrape-mercadona.yaml").read_bytes(),
        )
        self.assertEqual(
            assets["manifest.json"],
            {
                "version": "0.1.1",
                "commit": TARGET,
                "requires_named_shopping_lists": True,
                "images": {
                    name: f"gianluisdiana/{repo}@{digests[repo]}"
                    for name, repo in REPOSITORIES.items()
                },
            },
        )
        builds = [c for c in calls if c[:3] == ["docker", "buildx", "build"]]
        self.assertEqual(len(builds), 4)
        self.assertTrue(
            any("apps/server/src/JobConsole/Dockerfile" in c for c in builds)
        )
        client = next(c for c in builds if "apps/client/Dockerfile" in c)
        self.assertIn("NEXT_PUBLIC_REST_API_URL=/api/v1", client)
        self.assertEqual(calls[-1][:3], ["gh", "release", "edit"])

    def test_older_draft_cannot_publish_after_newer_draft_reserves_a_version(self):
        later = "c" * 40
        drafts: list[dict[str, Any]] = [
            {
                "tag_name": tag,
                "draft": True,
                "prerelease": False,
                "body": f"Release commit: {commit}",
                "assets": [],
            }
            for tag, commit in [("v0.1.1", TARGET), ("v0.1.2", later)]
        ]

        def fake_run(
            command: list[str] | tuple[str, ...], **kwargs: Any
        ) -> subprocess.CompletedProcess[str]:
            command = list(command)
            if command[:3] == ["gh", "api", "--paginate"]:
                return subprocess.CompletedProcess(command, 0, json.dumps([drafts]), "")
            if command[:2] == ["git", "rev-parse"]:
                return subprocess.CompletedProcess(command, 0, "b" * 40, "")
            return subprocess.CompletedProcess(command, 0, "", "")

        with (
            patch.dict(
                os.environ,
                {"RELEASE_COMMIT": TARGET, "GITHUB_REPOSITORY": "owner/repo"},
            ),
            patch("subprocess.run", side_effect=fake_run),
            self.assertRaisesRegex(RuntimeError, "superseded"),
        ):
            runpy.run_path(str(SCRIPT), run_name="__main__")

    def test_retry_reuses_recorded_digests_before_publishing_manifest(self):
        self.run_retry()

    def test_retry_keeps_mismatched_job_in_draft(self):
        self.run_retry(stale_job=True)

    def run_retry(self, stale_job: bool = False):
        calls: list[list[str]] = []
        digest = "sha256:" + "1" * 64
        draft: dict[str, Any] = {
            "tag_name": "v0.1.1",
            "draft": True,
            "prerelease": False,
            "body": f"Release commit: {TARGET}",
            "assets": [{"name": f"{name}.json"} for name in REPOSITORIES],
        }
        if stale_job:
            draft["assets"].append({"name": "migrate.yaml"})

        def fake_run(
            command: list[str] | tuple[str, ...], **kwargs: Any
        ) -> subprocess.CompletedProcess[str]:
            command = list(command)
            calls.append(command)
            if command[:3] == ["gh", "api", "--paginate"]:
                return subprocess.CompletedProcess(
                    command, 0, json.dumps([[draft]]), ""
                )
            if command[:2] == ["git", "rev-parse"]:
                return subprocess.CompletedProcess(command, 0, "b" * 40, "")
            if command[:3] == ["gh", "release", "download"]:
                name = command[command.index("--pattern") + 1]
                directory = Path(command[command.index("--dir") + 1])
                if name == "migrate.yaml":
                    (directory / name).write_text("version: 0")
                    return subprocess.CompletedProcess(command, 0, "", "")
                image = REPOSITORIES[name.removesuffix(".json")]
                (directory / name).write_text(
                    json.dumps(
                        {
                            "commit": TARGET,
                            "image": f"gianluisdiana/{image}",
                            "digest": digest,
                        }
                    )
                )
            return subprocess.CompletedProcess(command, 0, "", "")

        with (
            patch.dict(
                os.environ,
                {"RELEASE_COMMIT": TARGET, "GITHUB_REPOSITORY": "owner/repo"},
            ),
            patch("subprocess.run", side_effect=fake_run),
        ):
            if stale_job:
                with self.assertRaisesRegex(RuntimeError, "migrate.yaml"):
                    runpy.run_path(str(SCRIPT), run_name="__main__")
                self.assertFalse(any(c[:3] == ["gh", "release", "edit"] for c in calls))
                return
            runpy.run_path(str(SCRIPT), run_name="__main__")
        self.assertEqual(
            sum(
                command[:4] == ["docker", "buildx", "imagetools", "inspect"]
                for command in calls
            ),
            4,
        )
        self.assertFalse(
            any(command[:3] == ["docker", "buildx", "build"] for command in calls)
        )
        self.assertTrue(
            any(
                command[:3] == ["gh", "release", "upload"]
                and command[-1].endswith("manifest.json")
                for command in calls
            )
        )
        self.assertEqual(calls[-1][:3], ["gh", "release", "edit"])

    def test_existing_unrecorded_image_stops_without_overwriting_it(self):
        calls: list[list[str]] = []
        draft: dict[str, Any] = {
            "tag_name": "v0.1.1",
            "draft": True,
            "prerelease": False,
            "body": f"Release commit: {TARGET}",
            "assets": [],
        }

        def fake_run(
            command: list[str] | tuple[str, ...], **kwargs: Any
        ) -> subprocess.CompletedProcess[str]:
            command = list(command)
            calls.append(command)
            if command[:3] == ["gh", "api", "--paginate"]:
                return subprocess.CompletedProcess(
                    command, 0, json.dumps([[draft]]), ""
                )
            if command[:2] == ["git", "rev-parse"]:
                return subprocess.CompletedProcess(command, 0, "b" * 40, "")
            return subprocess.CompletedProcess(command, 0, "", "")

        with (
            patch.dict(
                os.environ,
                {"RELEASE_COMMIT": TARGET, "GITHUB_REPOSITORY": "owner/repo"},
            ),
            patch("subprocess.run", side_effect=fake_run),
            self.assertRaisesRegex(RuntimeError, "exists without a recorded digest"),
        ):
            runpy.run_path(str(SCRIPT), run_name="__main__")
        self.assertFalse(
            any(command[:3] == ["docker", "buildx", "build"] for command in calls)
        )
        self.assertFalse(
            any(command[:3] == ["gh", "release", "edit"] for command in calls)
        )


if __name__ == "__main__":
    unittest.main()
