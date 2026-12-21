import json
import runpy
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

from test_pull_release import MANIFEST

SCRIPT = Path(__file__).with_name("bootstrap.py")
ORIGIN = "https://ideapad.example.ts.net"


class BootstrapTest(unittest.TestCase):
    def setUp(self) -> None:
        directory = tempfile.TemporaryDirectory()
        self.addCleanup(directory.cleanup)
        release = Path(directory.name)
        (release / "manifest.json").write_text(json.dumps(MANIFEST))
        (release / "migrate.yaml").write_text(
            "version: 1\nuseCase: migrate\nparams: {}\n"
        )
        self.argv = [str(SCRIPT), str(release), ORIGIN]
        self.steps: list[str] = []
        self.migration_fails = False

    def kubectl(self, args: list[str], *, input: str = "", **kwargs: object) -> None:
        self.steps.append(" ".join(args) + input)
        if self.migration_fails and "job/migrate" in args:
            raise subprocess.CalledProcessError(1, args)

    def test_failed_migration_blocks_application(self) -> None:
        self.migration_fails = True
        with (
            patch.object(sys, "argv", self.argv),
            patch("subprocess.run", self.kubectl),
        ):
            with self.assertRaises(subprocess.CalledProcessError):
                runpy.run_path(str(SCRIPT), run_name="__main__")
        self.assertIn(MANIFEST["images"]["console"], "".join(self.steps))
        self.assertIn("--for=condition=complete", self.steps[-1])
        self.assertNotIn(MANIFEST["images"]["server"], "".join(self.steps))

    def test_pinned_stack_starts_only_after_migration(self) -> None:
        with (
            patch.object(sys, "argv", self.argv),
            patch("subprocess.run", self.kubectl),
        ):
            runpy.run_path(str(SCRIPT), run_name="__main__")
        before, after = "".join(self.steps).split(
            "--for=condition=complete job/migrate"
        )
        self.assertIn("PersistentVolumeClaim", before)
        self.assertIn("/jobs/migrate.yaml", before)
        self.assertIn(ORIGIN, after)
        for name in ("server", "client", "scraper"):
            self.assertIn(MANIFEST["images"][name], after)
            self.assertIn(f"rollout status deployment/{name}", after)
        self.assertIn("127.0.0.1:8089", after)
