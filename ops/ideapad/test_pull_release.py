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
RELEASE: dict[str, Any] = {
    "tag_name": "v0.1.1",
    "immutable": True,
    "assets": [
        {
            "name": name,
            "browser_download_url": BASE.replace("manifest.json", name),
            "state": "uploaded",
        }
        for name in ("manifest.json", "migrate.yaml")
    ],
}


class ImagePullTests(unittest.TestCase):
    def test_incomplete_or_mutable_release_is_rejected_before_manifest_download(self):
        main = runpy.run_path(str(SCRIPT))["main"]
        for change in (
            {"assets": [RELEASE["assets"][0]]},
            {"immutable": False},
        ):
            with self.subTest(change=change):

                def release_only(url: str) -> object:
                    self.assertTrue(url.endswith("/releases/latest"))
                    return {**RELEASE, **change}

                with (
                    patch.dict(main.__globals__, {"get_json": release_only}),
                    self.assertRaises(ValueError),
                ):
                    main()

    def test_failed_pull_preserves_previous_manifest(self):
        with tempfile.TemporaryDirectory() as directory:
            module = runpy.run_path(str(SCRIPT))
            state = Path(directory) / "manifest.json"
            state.write_text('{"version":"old"}', encoding="utf-8")
            release = RELEASE
            manifest: dict[str, Any] = {
                "version": "0.1.1",
                "commit": "1" * 40,
                "images": {
                    "server": "gianluisdiana/metaspesa_rest_api@" + DIGEST,
                    "client": "gianluisdiana/metaspesa_client@" + DIGEST,
                    "scraper": "gianluisdiana/metaspesa_scraper@" + DIGEST,
                    "console": "gianluisdiana/metaspesa_console@" + DIGEST,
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
            release = RELEASE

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
        release = RELEASE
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
