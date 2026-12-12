import json
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).with_name("release_plan.py")


class ReleasePlanTests(unittest.TestCase):
    def test_reserved_version_is_never_reused_for_another_release(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            git("tag", "v0.1.0")
            git("commit", "--allow-empty", "-m", "fix: price")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v0.1.0",
                    "--target",
                    "HEAD",
                    "--reserved",
                    "0.1.1",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            self.assertEqual(json.loads(result.stdout)["version"], "0.1.2")

    def test_breaking_footer_on_non_feature_bumps_stable_major(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            git("tag", "v1.2.3")
            git(
                "commit",
                "--allow-empty",
                "-m",
                "refactor: change API",
                "-m",
                "BREAKING CHANGE: clients must update",
            )
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v1.2.3",
                    "--target",
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            self.assertEqual(json.loads(result.stdout)["version"], "2.0.0")

    def test_refuses_a_baseline_that_is_not_an_ancestor(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            initial = git("rev-parse", "HEAD")
            git("commit", "--allow-empty", "-m", "feat: alternate")
            git("tag", "v1.0.0")
            git("checkout", "--detach", initial)
            git("commit", "--allow-empty", "-m", "fix: current")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v1.0.0",
                    "--target",
                    "HEAD",
                ],
                check=False,
                capture_output=True,
                text=True,
            )
            self.assertNotEqual(result.returncode, 0)

    def test_title_validation_rejects_unknown_type(self):
        result = subprocess.run(
            [sys.executable, str(SCRIPT), "--validate-title", "banana: bad"],
            check=False,
            capture_output=True,
            text=True,
        )
        self.assertNotEqual(result.returncode, 0)

    def test_title_validation_accepts_scoped_breaking_change(self):
        result = subprocess.run(
            [
                sys.executable,
                str(SCRIPT),
                "--validate-title",
                "feat(api)!: change response",
            ],
            check=False,
            capture_output=True,
            text=True,
        )
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_unknown_type_is_not_a_valid_commit(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            git("tag", "v1.0.0")
            git("commit", "--allow-empty", "-m", "banana: add fruit")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v1.0.0",
                    "--target",
                    "HEAD",
                ],
                check=False,
                capture_output=True,
                text=True,
            )
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("invalid Conventional Commit", result.stderr)

    def test_baseline_commit_can_be_used_without_a_tag(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "old history")
            baseline = git("rev-parse", "HEAD")
            git("commit", "--allow-empty", "-m", "fix: correct price")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    baseline,
                    "--base-version",
                    "0.1.0",
                    "--target",
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            self.assertEqual(json.loads(result.stdout)["version"], "0.1.1")

    def test_feature_since_stable_release_bumps_minor(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            git("tag", "v1.2.3")
            git("commit", "--allow-empty", "-m", "feat: add shopping")
            git("commit", "--allow-empty", "-m", "fix: correct price")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v1.2.3",
                    "--target",
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            self.assertEqual(json.loads(result.stdout)["version"], "1.3.0")

    def test_invalid_commit_prevents_release(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            git("tag", "v1.0.0")
            git("commit", "--allow-empty", "-m", "Bump package")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v1.0.0",
                    "--target",
                    "HEAD",
                ],
                check=False,
                capture_output=True,
                text=True,
            )
            self.assertNotEqual(result.returncode, 0)
            self.assertIn("invalid Conventional Commit", result.stderr)

    def test_pre_release_breaking_change_bumps_minor(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            git("tag", "v0.2.0")
            git("commit", "--allow-empty", "-m", "feat!: change API")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v0.2.0",
                    "--target",
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            self.assertEqual(json.loads(result.stdout)["version"], "0.3.0")

    def test_unreleased_feature_and_fix_use_one_patch_before_one(self):
        with tempfile.TemporaryDirectory() as directory:
            repo = Path(directory)

            def git(*args: str) -> str:
                return subprocess.run(
                    ["git", *args], cwd=repo, check=True, capture_output=True, text=True
                ).stdout.strip()

            git("init")
            git("config", "user.email", "test@example.com")
            git("config", "user.name", "Test")
            git("commit", "--allow-empty", "-m", "chore: initial")
            git("tag", "v0.2.0")
            git("commit", "--allow-empty", "-m", "feat: add shopping")
            git("commit", "--allow-empty", "-m", "fix: correct price")
            result = subprocess.run(
                [
                    sys.executable,
                    str(SCRIPT),
                    "--repo",
                    str(repo),
                    "--base",
                    "v0.2.0",
                    "--target",
                    "HEAD",
                ],
                check=True,
                capture_output=True,
                text=True,
            )
            self.assertEqual(json.loads(result.stdout)["version"], "0.2.1")


if __name__ == "__main__":
    unittest.main()
