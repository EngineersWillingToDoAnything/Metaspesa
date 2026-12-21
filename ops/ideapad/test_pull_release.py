import json
import runpy
import subprocess
import tempfile
import unittest
from pathlib import Path
from typing import Any
from unittest.mock import Mock, patch

SCRIPT = Path(__file__).with_name("pull-release.py")
DIGEST = "sha256:" + "a" * 64
BASE = (
    "https://github.com/EngineersWillingToDoAnything/Metaspesa/releases/download/v0.1.1"
)
RELEASE: dict[str, Any] = {
    "tag_name": "v0.1.1",
    "immutable": True,
    "assets": [
        {
            "name": name,
            "browser_download_url": f"{BASE}/{name}",
            "state": "uploaded",
        }
        for name in ("manifest.json", "migrate.yaml")
    ],
}


MANIFEST: dict[str, Any] = {
    "version": "0.1.1",
    "commit": "1" * 40,
    "images": {
        "server": "gianluisdiana/metaspesa_rest_api@" + DIGEST,
        "client": "gianluisdiana/metaspesa_client@" + DIGEST,
        "scraper": "gianluisdiana/metaspesa_scraper@" + DIGEST,
        "console": "gianluisdiana/metaspesa_console@" + DIGEST,
    },
}


class ImagePullTests(unittest.TestCase):
    def test_incomplete_or_mutable_release_is_rejected_before_manifest_download(self):
        main = runpy.run_path(str(SCRIPT))["main"]
        for change in (
            {"assets": [RELEASE["assets"][0]]},
            {"immutable": False},
            {"assets": [*RELEASE["assets"], RELEASE["assets"][0]]},
        ):
            with self.subTest(change=change):
                release_only = Mock(return_value={**RELEASE, **change})

                with (
                    patch.dict(main.__globals__, {"get_json": release_only}),
                    self.assertRaises(ValueError),
                ):
                    main()
                release_only.assert_called_once_with(
                    "https://api.github.com/repos/EngineersWillingToDoAnything/Metaspesa/releases/latest"
                )

    def test_failed_pull_preserves_previous_manifest(self):
        with tempfile.TemporaryDirectory() as directory:
            module = runpy.run_path(str(SCRIPT))
            state = Path(directory) / "manifest.json"
            state.write_text('{"version":"old"}', encoding="utf-8")

            def fake_get_json(url: str) -> object:
                return RELEASE if url == module["API"] else MANIFEST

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

            def fake_get_json(url: str) -> object:
                return RELEASE if url == module["API"] else MANIFEST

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
                set(MANIFEST["images"].values()),
            )
            self.assertEqual(json.loads(state.read_text()), MANIFEST)

    def test_rejects_unexpected_image_before_pulling(self):
        module = runpy.run_path(str(SCRIPT))
        manifest = {
            "version": "0.1.1",
            "commit": "1" * 40,
            "images": {name: "attacker/image@" + DIGEST for name in MANIFEST["images"]},
        }

        def fake_get_json(url: str) -> object:
            return RELEASE if url == module["API"] else manifest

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
