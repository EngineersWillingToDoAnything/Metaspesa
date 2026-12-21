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

Select a published immutable [four-image release](../../.github/RELEASING.md#k3s-release-contract). Download both assets from that tag into a new directory on a workstation and copy it to the host. Docker's local image store is separate from K3s containerd. Ensure the node can pull the published digests.

```sh
# Workstation, with TAG set to the selected vX.Y.Z
mkdir "$TAG" && gh release download "$TAG" --repo EngineersWillingToDoAnything/Metaspesa \
  --pattern manifest.json --pattern migrate.yaml --dir "$TAG" &&
  ssh ideapad-server "mkdir '$TAG'" &&
  scp "$TAG/manifest.json" "$TAG/migrate.yaml" "ideapad-server:$TAG/"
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

The timer selects the highest published immutable version with both release assets. It pulls all four digests into K3s containerd and saves the manifest and migration YAML together in `/var/lib/metaspesa-release-pull/vX.Y.Z.json`. The pull and deployment share a lock. A poll for the active version leaves workloads alone. After migration succeeds, the poller switches the scraper, API and web images, waits for ready deployments and probes the web root and `/api/v1/markets` through the local proxy. `deployment.json` records the active and previous manifests. Use the private HTTPS origin for an additional browser check.

### Planned maintenance

The release author checks compatibility with the deployed API and ingestion, including migrations from any skipped releases. For incompatible changes, stop the timer **before approving publication** and let any running service invocation finish. Arrange downtime and suspend any ingestion schedule or external trigger. Wait for in-flight ingestion to finish and keep manual jobs paused. The bootstrap installation has no ingestion schedule.

```sh
sudo systemctl stop metaspesa-image-pull.timer
sudo systemctl show -p ActiveState -p SubState metaspesa-image-pull.service
# After the service has finished and ingestion has drained:
sudo python3 /usr/local/lib/metaspesa/pull-release.py --maintenance "$TAG"
```

The maintenance command pins the requested tag, scales the API to zero and waits for its pods to exit before migration. After successful migration it starts the target API with the original replica count. Resume compatible ingestion and restart the timer after verifying the release. On failure, leave the timer and ingestion paused while following the recovery procedure.

### Recover a failed deployment

Start with `sudo journalctl -u metaspesa-image-pull.service` and `sudo cat /var/lib/metaspesa-release-pull/deployment.json`. The attempt records the target manifest, migration Job name, original API replica count and available migration history snapshots. Use the recorded Job name in these commands.

```sh
sudo k3s kubectl -n metaspesa describe "job/$JOB"
sudo k3s kubectl -n metaspesa logs "job/$JOB"
sudo k3s kubectl -n metaspesa get events --sort-by=.lastTimestamp
```

A failed migration or interrupted deployment blocks future polls. A failed rollout automatically restores and verifies the previous images only if the migration Job succeeded and PostgreSQL migration history stayed unchanged. The timer skips a release that was automatically rolled back until a newer complete release becomes available. A rollout after a schema change, unknown migration history, or failed restoration needs operator review.

Before switching images manually, inspect the Job, confirm it is terminal and assess the actual schema and compatibility of the intended release. Repair the migration or workloads as appropriate. For maintenance, restore the recorded API replica count once the selected images can serve safely. After the selected deployment is healthy, run `sudo python3 /usr/local/lib/metaspesa/pull-release.py --resolve "$TAG"` with either the active or attempted tag from the record. The command checks for a running migration Job and verifies the selected images and web/API health before clearing the block. The Job, ConfigMap and pulled release bundle remain available for diagnosis.
