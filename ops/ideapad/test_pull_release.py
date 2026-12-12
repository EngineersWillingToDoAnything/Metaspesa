import json
import runpy
import subprocess
import tempfile
import unittest
from pathlib import Path
from typing import Any
from unittest.mock import patch

SCRIPT = Path(__file__).with_name("pull-release.py")
DIGEST = "sha256:" + "a" * 64
BASE = "https://github.com/EngineersWillingToDoAnything/Metaspesa/releases/download/v0.1.1/manifest.json"


class ImagePullTests(unittest.TestCase):
    def test_failed_pull_preserves_previous_manifest(self):
        with tempfile.TemporaryDirectory() as directory:
            module = runpy.run_path(str(SCRIPT))
            state = Path(directory) / "manifest.json"
            state.write_text('{"version":"old"}', encoding="utf-8")
            release = {
                "tag_name": "v0.1.1",
                "assets": [{"name": "manifest.json", "browser_download_url": BASE}],
            }
            manifest: dict[str, Any] = {
                "version": "0.1.1",
                "commit": "1" * 40,
                "images": {
                    name: image + "@" + DIGEST
                    for name, image in module["IMAGES"].items()
                },
            }

            def fake_get_json(url: str) -> object:
                return release if url == module["API"] else manifest

            main = module["main"]
            with (
                patch.dict(
                    main.__globals__,
                    {
                        "STATE": state,
                        "get_json": fake_get_json,
                    },
                ),
                patch(
                    "subprocess.run",
                    side_effect=subprocess.CalledProcessError(1, "docker"),
                ),
                self.assertRaises(subprocess.CalledProcessError),
            ):
                main()
            self.assertEqual(json.loads(state.read_text()), {"version": "old"})

    def test_pulls_exact_manifest_digests_and_records_only_after_success(self):
        with tempfile.TemporaryDirectory() as directory:
            module = runpy.run_path(str(SCRIPT))
            state = Path(directory) / "manifest.json"
            manifest: dict[str, Any] = {
                "version": "0.1.1",
                "commit": "1" * 40,
                "images": {
                    name: image + "@" + DIGEST
                    for name, image in module["IMAGES"].items()
                },
            }
            release = {
                "tag_name": "v0.1.1",
                "assets": [{"name": "manifest.json", "browser_download_url": BASE}],
            }

            def fake_get_json(url: str) -> object:
                return release if url == module["API"] else manifest

            main = module["main"]
            with (
                patch.dict(
                    main.__globals__,
                    {
                        "STATE": state,
                        "get_json": fake_get_json,
                    },
                ),
                patch("subprocess.run") as run,
            ):
                main()
            self.assertEqual(run.call_count, 4)
            self.assertEqual(
                {call.args[0][2] for call in run.call_args_list},
                set(manifest["images"].values()),
            )
            self.assertEqual(json.loads(state.read_text()), manifest)

    def test_rejects_unexpected_image_before_pulling(self):
        module = runpy.run_path(str(SCRIPT))
        release = {
            "tag_name": "v0.1.1",
            "assets": [{"name": "manifest.json", "browser_download_url": BASE}],
        }
        manifest = {
            "version": "0.1.1",
            "commit": "1" * 40,
            "images": {name: "attacker/image@" + DIGEST for name in module["IMAGES"]},
        }

        def fake_get_json(url: str) -> object:
            return release if url == module["API"] else manifest

        main = module["main"]
        with (
            patch.dict(
                main.__globals__,
                {"get_json": fake_get_json},
            ),
            patch("subprocess.run") as run,
            self.assertRaises(ValueError),
        ):
            main()
        run.assert_not_called()


if __name__ == "__main__":
    unittest.main()
