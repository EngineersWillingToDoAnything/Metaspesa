# First private K3s installation

Use this once on a fresh single-node Debian host. Keep the existing Compose volumes and Serve target intact until the new stack passes local checks. The K3s database starts empty. No release timer, ingestion schedule or observability stack is required.

## Prepare the host

Use a tailnet with MagicDNS and HTTPS enabled. Give named guests only TCP 443 on the IdeaPad tag and the operator TCP 443 and TCP 22. Remove overlapping broad grants. Verify key-based SSH over Tailscale before installing. The installer blocks new remote SSH connections outside tailscale0. Keep a local console available until you verify a second SSH connection. Keep Funnel and router forwarding off.

Check AC power, network recovery and lid-close settings. Check free memory and disk with `free -h` and `df -h /`. Stop the old Compose project without removing volumes if both stacks would exceed capacity. Arrange a maintenance window before switching users to the empty database.

### Operator handoff

The agent can stage the installer and release assets over SSH and check the app over HTTPS. The operator runs privileged commands from a terminal they control. Open an interactive session from your workstation using the host key you already verified.

```sh
ssh -t -o StrictHostKeyChecking=yes ideapad-server
```

Enter the sudo password only when that terminal prompts you. Share command results with the agent and redact secrets.

On the IdeaPad, change into the staged installer directory. Run the following with curl, nftables and Python 3 installed.

```sh
sudo sh install-k3s.sh
sudo nft list table inet metaspesa
sudo k3s kubectl get nodes,storageclasses
```

The [K3s installer](https://docs.k3s.io/quick-start) enables the server at boot. The systemd drop-in reloads a dedicated nftables table before K3s starts. It assumes the default pod and service networks, cni0 and one server. Preserve this table when reloading host firewall rules. Check [K3s networking requirements](https://docs.k3s.io/installation/requirements) before changing these defaults. Confirm the Kubernetes API, kubelet and raw workloads are unreachable from other machines.

## Pin and migrate

Select a published immutable [four-image release](../../.github/RELEASING.md#k3s-release-contract). Download its manifest and console YAML files into a new directory on a workstation and copy it to the host. Docker's local image store is separate from K3s containerd. Ensure the node can pull the published digests. For an older bootstrap tag, omit the scrape file from the download and copy commands.

```sh
# Workstation, with TAG set to the selected vX.Y.Z
mkdir "$TAG" && gh release download "$TAG" --repo EngineersWillingToDoAnything/Metaspesa \
  --pattern manifest.json --pattern migrate.yaml --pattern scrape-mercadona.yaml --dir "$TAG" &&
  ssh ideapad-server "mkdir '$TAG'" &&
  scp "$TAG/manifest.json" "$TAG/migrate.yaml" "$TAG/scrape-mercadona.yaml" "ideapad-server:$TAG/"
```

On the server set TAG to the same value and ORIGIN to the exact HTTPS URL shown by Tailscale, without a trailing slash.

```sh
sudo python3 bootstrap.py "$HOME/$TAG" "$ORIGIN"
sudo k3s kubectl -n metaspesa get pods,pvc,jobs,services
curl -fsS http://127.0.0.1:8089/ -o /dev/null
curl -fsS http://127.0.0.1:8089/api/v1/markets
```

The command creates the metaspesa namespace and generates credentials once. An existing namespace stops the install. Keep the runtime Secret and local-path claim. Deleting the namespace or claim can destroy the data. A failed migration leaves the Job for inspection and blocks the API. Inspect `sudo k3s kubectl -n metaspesa describe job migrate`, `sudo k3s kubectl -n metaspesa logs job/migrate` and pod events. Resolve the cause and assess schema state before retrying any migration. Keep the prior Serve target during recovery.

## Switch and verify

Record `sudo tailscale serve status`. After local checks pass, run `sudo tailscale serve --bg http://127.0.0.1:8089`. Verify the HTTPS root and /api/v1/markets. To return to a still-running Compose instance use its recorded target (normally http://127.0.0.1:8088). The databases are independent. Writes do not follow a switch.

1. From a named guest phone over cellular, verify HTTPS with Tailscale connected and loss of access when disconnected. Confirm SSH and raw ports are denied to guests and operator SSH still works.
2. Register a fresh shopper, sign in, create a uniquely named shopping list and reload it. Confirm the write succeeds with the session cookie. Check memory, disk, pod restarts and events before retiring Compose. Stop the old project without removing volumes to prevent duplicate work after boot.
3. With the lid closed on AC, reboot during the maintenance window. Without local login, reconnect over HTTPS, sign in again, find the same list and make another write. Confirm operator SSH, the bound claim, ready pods and Serve status. Record release, list ID and results. Keep automated deployment disabled until verification succeeds.

## Enable local release deployment

After verifying the bootstrap release, install the poller from the checkout. The installer pauses an existing timer during an upgrade. If a release operation is running, let it finish and rerun the installer. Adopt the **running** release using the manifest from its bootstrap directory, then enable polling.

```sh
sudo sh install-image-pull.sh
sudo python3 /usr/local/lib/metaspesa/pull-release.py --adopt "$HOME/$TAG/manifest.json"
sudo systemctl enable --now metaspesa-image-pull.timer
sudo systemctl start metaspesa-image-pull.service
sudo journalctl -u metaspesa-image-pull.service -n 100 --no-pager
```

The timer selects the highest published immutable version with the manifest, migration YAML and scrape YAML. It pulls all four digests into K3s containerd and saves those assets in `/var/lib/metaspesa-release-pull/vX.Y.Z.json`. The pull and deployment share a lock. A poll for the active version leaves workloads alone. After migration succeeds, the poller switches the scraper, API and web images, waits for ready deployments and probes the sign-in page and `/api/v1/markets` through the local proxy. It then points the ingestion CronJob at the target console image and YAML. Adoption also configures the schedule when the scrape YAML is present alongside the bootstrap manifest. `deployment.json` records the active and previous manifests. Use the private HTTPS origin for an additional browser check.

Install the updated poller on the IdeaPad before publishing the Field Notes v9 cutover release. The installed poller runs a read-only count of active temporary Shopping Lists in the IdeaPad database before migration or any workload switch, including during planned maintenance. A verified zero lets deployment proceed. If the count is nonzero, name the lists in the currently serving release. If the count cannot be verified, check the service journal and restore database access. The timer checks again on its next poll.

### Require names when creating Shopping Lists

Publish and verify the current-API Field Notes v9 cutover release separately before publishing a release whose manifest sets `requires_named_shopping_lists`. Install the poller that understands this flag on the IdeaPad before publishing that release.

Once the legacy frontend is retired as a rollback target, record the tag of the earliest release approved for rollback whose frontend always supplies a non-blank list name. Write the tag as a single line to `/var/lib/metaspesa-release-pull/named-list-rollback-floor`. The current active release must be that version or newer. The poller uses the active release's images for automatic recovery, so it holds the first flagged release when the record is missing or invalid, or the active release predates it.

Use planned maintenance for the first flagged release. The poller counts temporary lists before stopping the old API and repeats the count after its pods drain. If the second check fails, the poller restores and verifies the old API before reporting the reason in the service journal. This lets a Shopper name any remaining temporary list before a retry.

The migration removes the temporary-list column. The poller then rolls out the new frontend while the API is still stopped and resumes the API with the new image. Automatic image rollback requires unchanged migration history, so a failed rollout after this migration requires operator recovery. Later polls detect the new schema and check for unnamed active lists. After promotion, verify on the private HTTPS origin that a Shopper can create a named list, rename it and reload the saved name. Shoppers with a tab open from before maintenance can reload it to pick up the new frontend.

## Run and verify ingestion

The `scrape-mercadona` CronJob runs daily at 04:00 Atlantic/Canary time using the release's Mercadona configuration for postal code `38320`. Create the Mercadona market and the required brands in the catalogue before verifying ingestion.

Check the current scrape Jobs before starting a manual Job from the active template. If a Job is still running, wait for it to finish.

```sh
k() { sudo k3s kubectl -n metaspesa "$@"; }
k get jobs -l app=scrape-mercadona
job="scrape-mercadona-manual-$(date +%s)"
k create job "$job" --from=cronjob/scrape-mercadona &&
  k logs -f "job/$job" --pod-running-timeout=5m
k get job "$job"
```

For rollout verification, inspect the CronJob's console digest and ConfigMap reference with `k get cronjob scrape-mercadona -o yaml`. Compare them with the active release's manifest and scrape YAML. After the first daily run becomes due, find its Job with `k get jobs -l app=scrape-mercadona` and inspect its output and status. Verify that a successful run adds observations to the catalogue.

A scrape failure leaves a Failed Job with diagnostic output in `k logs job/JOB_NAME`. Observations committed before the failure stay in the catalogue.

### Planned maintenance

The release author checks compatibility with the deployed API and ingestion, including migrations from any skipped releases. For incompatible changes, stop the timer **before approving publication** and let any running service invocation finish. Arrange downtime, suspend the CronJob if it exists and stop triggering manual Jobs. Use the Job conditions to confirm every submitted scrape has completed or failed before continuing.

```sh
sudo systemctl stop metaspesa-image-pull.timer
sudo systemctl show -p ActiveState -p SubState metaspesa-image-pull.service
sudo k3s kubectl -n metaspesa patch cronjob/scrape-mercadona --type=merge -p '{"spec":{"suspend":true}}'
sudo k3s kubectl -n metaspesa get jobs -l app=scrape-mercadona
# After the service has finished and ingestion has drained:
sudo python3 /usr/local/lib/metaspesa/pull-release.py --maintenance "$TAG"
```

The maintenance command pins the requested tag, scales the API to zero and waits for its pods to exit before migration. After successful migration it starts the target API with the original replica count. After verifying the release, resume a suspended CronJob with `sudo k3s kubectl -n metaspesa patch cronjob/scrape-mercadona --type=merge -p '{"spec":{"suspend":false}}'` and restart the timer. On failure, leave the timer and ingestion paused while following the recovery procedure.

### Recover a failed deployment

Start with `sudo journalctl -u metaspesa-image-pull.service` and `sudo cat /var/lib/metaspesa-release-pull/deployment.json`. The attempt records the target manifest, migration Job name, original API replica count and available migration history snapshots. Use the recorded Job name in these commands.

```sh
sudo k3s kubectl -n metaspesa describe "job/$JOB"
sudo k3s kubectl -n metaspesa logs "job/$JOB"
sudo k3s kubectl -n metaspesa get events --sort-by=.lastTimestamp
```

A failed migration or interrupted deployment blocks future polls. A failed rollout automatically restores and verifies the previous images only if the migration Job succeeded and PostgreSQL migration history stayed unchanged. The timer skips a release that was automatically rolled back until a newer complete release becomes available. A rollout after a schema change, unknown migration history, or failed restoration needs operator review.

Before switching images manually, inspect the Job, confirm it is terminal and assess the actual schema and compatibility of the intended release. Repair the migration or workloads as appropriate. For maintenance, restore the recorded API replica count once the selected images can serve safely. After the selected deployment is healthy, run `sudo python3 /usr/local/lib/metaspesa/pull-release.py --resolve "$TAG"` with either the active or attempted tag from the record. The command checks for a running migration Job and verifies the selected images and web/API health before clearing the block. The Job, ConfigMap and pulled release bundle remain available for diagnosis.
