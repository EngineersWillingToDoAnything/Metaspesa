# Releasing Metaspesa

Merge a pull request with the `release` label to create a release. Merges without the label are included in the next release. PR titles must use one of `build`, `chore`, `ci`, `docs`, `feat`, `fix`, `perf`, `refactor`, `revert`, `style`, or `test` as a Conventional Commit type. Use a breaking marker (`!` or a `BREAKING CHANGE:` footer) where applicable.

The baseline is Git tag `v0.1.0`. Before 1.0.0, breaking changes bump minor; other changes bump patch. After 1.0.0, breaking changes bump major, features bump minor, and other changes bump patch. `1.0.0` is a deliberate milestone.

The workflow reruns CI against the merged commit, then publishes four amd64 images and a GitHub release containing `manifest.json`. The manifest names each image by digest. A failed publishing run can be retried from GitHub Actions. If a pushed image has no recorded receipt, the retry stops for manual investigation instead of overwriting it. A newer release reserves a different version and supersedes older incomplete drafts.

## Repository setup

After this workflow reaches `main`, add `Conventional PR title` and `Release planning` to the required checks and restrict the existing main branch ruleset to squash merges. Add a commit-message rule requiring the same Conventional Commit types: a merger can edit the squash commit message after the PR title has passed its check. Enable immutable releases in the repository settings before publishing, so published manifests and release tags cannot be changed.

## Pull a release on the IdeaPad

The `metaspesa-image-pull.timer` checks for the latest published release every five minutes and after boot. It pulls all four images by digest and records the completed manifest at `/var/lib/metaspesa-release-pull/manifest.json`. Pulling does not switch or restart running services. To install it on a host, run `sudo sh ops/ideapad/install-image-pull.sh` from the checkout. Check its result with `systemctl status metaspesa-image-pull.timer` and `journalctl -u metaspesa-image-pull.service`.

Download `manifest.json` from the published GitHub release. The following commands pin the four application images in the private Compose overlay; retain the manifest with the deployment configuration for recovery.

```bash
export METASPESA_SERVER_IMAGE="$(jq -r '.images.server' manifest.json)"
export METASPESA_CLIENT_IMAGE="$(jq -r '.images.client' manifest.json)"
export METASPESA_SCRAPER_IMAGE="$(jq -r '.images.scraper' manifest.json)"
export METASPESA_MIGRATIONS_IMAGE="$(jq -r '.images.migrations' manifest.json)"
docker compose --env-file .env -f compose.yaml -f compose.private.yaml --profile tools pull server client scraper migrations
```

Run the command from the `apps` directory with the private deployment environment configured. Deployment, backups, and migration approval remain governed by issue #258.
