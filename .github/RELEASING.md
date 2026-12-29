# Releasing Metaspesa

Merge a pull request with the `release` label to create a release. Merges without the label are included in the next release. PR titles must use one of `build`, `chore`, `ci`, `docs`, `feat`, `fix`, `perf`, `refactor`, `revert`, `style`, or `test` as a Conventional Commit type. Use a breaking marker (`!` or a `BREAKING CHANGE:` footer) where applicable.

The baseline is Git tag `v0.1.0`. Before 1.0.0, breaking changes bump minor; other changes bump patch. After 1.0.0, breaking changes bump major, features bump minor, and other changes bump patch. `1.0.0` is a deliberate milestone.

The workflow reruns CI against the merged commit, then publishes four amd64 images and a GitHub release containing `manifest.json`. The manifest names each image by digest. A failed publishing run can be retried from GitHub Actions. If a pushed image has no recorded receipt, the retry stops for manual investigation instead of overwriting it. A newer release reserves a different version and supersedes older incomplete drafts.

## Repository setup

After this workflow reaches `main`, add `Conventional PR title` and `Release planning` to the required checks and restrict the existing main branch ruleset to squash merges. Add a commit-message rule requiring the same Conventional Commit types: a merger can edit the squash commit message after the PR title has passed its check. Enable immutable releases in the repository settings before publishing, so published manifests and release tags cannot be changed.

## Pull a release on the IdeaPad

The `metaspesa-image-pull.timer` checks for the newest complete release every five minutes and after boot. The IdeaPad pulls all four images into K3s and captures a signed-in browser session before migration. It applies pending migrations from the target console image and YAML, then switches workloads, checks local web and API health, and runs browser acceptance through the private HTTPS origin. Follow the [IdeaPad K3s runbook](../ops/ideapad/README.md#enable-local-release-deployment) to configure the browser gate, enable polling, schedule maintenance or recover a failed release.

## K3s release contract

For the first manual deployment and the operator handoff, follow the [IdeaPad K3s runbook](../ops/ideapad/README.md).

Configure Docker Hub credentials with push access to the four repositories under `gianluisdiana`. The manifest maps `server`, `client`, `scraper` and `console` to digest references for `metaspesa_rest_api`, `metaspesa_client`, `metaspesa_scraper` and `metaspesa_console`. Its `version` omits the tag's leading `v` and `commit` is the verified merge SHA.

Use published immutable releases. A release eligible for automatic deployment includes the manifest and both console YAML files. Set `TAG` to the selected release and download into an empty directory.

```sh
gh release download "$TAG" --repo EngineersWillingToDoAnything/Metaspesa \
  --pattern manifest.json --pattern migrate.yaml --pattern scrape-mercadona.yaml
```

Mount the release's `migrate.yaml` read-only at `/jobs/migrate.yaml` and pass that path as the sole argument to the `images.console` image. Supply `POSTGRES_CONNECTION_STRING` from a Kubernetes Secret. The console replaces the Compose migration service in K3s releases. A failed upload leaves the release in draft. A retry checks any existing YAML against the verified checkout before publishing.

After the web, API and private HTTPS browser checks pass, the deployer applies the Mercadona CronJob with the same console digest and mounts the release's `scrape-mercadona.yaml` from an immutable ConfigMap. It then records the candidate as active.

The client uses `/api/v1` on the private HTTPS origin. Route that path to the API. At runtime set the API's `BrowserSecurity__AllowedOrigins__0` to the exact HTTPS origin and `ASPNETCORE_ENVIRONMENT=Production`. Set the client's server-side `REST_API_URL` to the internal API service URL including `/api/v1`.

Manifests with `requires_named_shopping_lists: true` identify releases whose create API requires a name. Install the updated IdeaPad poller before publishing the first flagged release. The deployer requires an approved rollback target and a fresh zero count of active temporary Shopping Lists. Follow the [IdeaPad rollout procedure](../ops/ideapad/README.md#require-names-when-creating-shopping-lists).
