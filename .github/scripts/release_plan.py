"""Calculate a release version from conventional commits in a Git range."""

import argparse
import json
import re
import subprocess

SUBJECT = re.compile(
    r"^(?P<type>build|chore|ci|docs|feat|fix|perf|refactor|revert|style|test)(?:\([\w./-]+\))?(?P<breaking>!)?: .*\S$"
)
VERSION = re.compile(r"^v?(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--repo", default=".")
    parser.add_argument("--base")
    parser.add_argument("--base-version")
    parser.add_argument("--reserved", action="append", default=[])
    parser.add_argument("--target")
    parser.add_argument("--validate-title")
    args = parser.parse_args()
    if args.validate_title is not None:
        if not SUBJECT.fullmatch(args.validate_title):
            parser.error("invalid Conventional Commit title")
        return
    if not args.base or not args.target:
        parser.error("--base and --target are required for release planning")
    match = VERSION.fullmatch(args.base_version or args.base)
    if not match:
        parser.error("base must be a semantic version tag")
    major, minor, patch = map(int, match.groups())
    ancestor = subprocess.run(
        ["git", "merge-base", "--is-ancestor", args.base, args.target],
        cwd=args.repo,
        check=False,
        capture_output=True,
        text=True,
    )
    if ancestor.returncode != 0:
        parser.error("release baseline must be an ancestor of the target")
    result = subprocess.run(
        ["git", "log", "--no-merges", "--format=%B%x00", f"{args.base}..{args.target}"],
        cwd=args.repo,
        check=True,
        capture_output=True,
        text=True,
    )
    commits = [item.strip() for item in result.stdout.split("\0") if item.strip()]
    if not commits:
        parser.error("no unreleased commits")
    breaking = feature = False
    for commit in commits:
        subject = commit.splitlines()[0]
        parsed = SUBJECT.fullmatch(subject)
        if not parsed:
            parser.error(f"invalid Conventional Commit: {subject}")
        breaking |= bool(parsed["breaking"]) or bool(
            re.search(r"^BREAKING[ -]CHANGE: .+", commit, re.MULTILINE)
        )
        feature |= parsed["type"] == "feat"
    if major == 0:
        major, minor, patch = (
            (major, minor + 1, 0) if breaking else (major, minor, patch + 1)
        )
    elif breaking:
        major, minor, patch = major + 1, 0, 0
    elif feature:
        minor, patch = minor + 1, 0
    else:
        patch += 1
    reserved: set[tuple[int, int, int]] = set()
    for version in args.reserved:
        parsed_version = VERSION.fullmatch(version)
        if not parsed_version:
            parser.error(f"invalid reserved version: {version}")
        reserved.add(
            (int(parsed_version[1]), int(parsed_version[2]), int(parsed_version[3]))
        )
    if reserved and (major, minor, patch) <= max(reserved):
        major, minor, patch = max(reserved)
        patch += 1
    print(json.dumps({"version": f"{major}.{minor}.{patch}"}))


if __name__ == "__main__":
    main()
