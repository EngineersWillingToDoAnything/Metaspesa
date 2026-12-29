#!/bin/sh
set -eu

if [ "$(id -u)" -ne 0 ]; then
  echo "Run this installer with sudo." >&2
  exit 1
fi

source_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
timer=metaspesa-image-pull.timer
if systemctl is-enabled --quiet "$timer" || systemctl is-active --quiet "$timer"; then
  systemctl disable --now "$timer"
fi
case "$(systemctl show -p ActiveState --value metaspesa-image-pull.service)" in
  active|activating|deactivating|reloading)
    echo "Wait for the current release operation to finish, then rerun this installer." >&2
    exit 1
    ;;
esac

install -d -m 755 /usr/local/lib/metaspesa
install -d -m 755 /usr/local/lib/metaspesa/k3s
runner=/usr/local/lib/metaspesa/browser
browser_home=/var/lib/metaspesa-release-browser
if ! id metaspesa-browser >/dev/null 2>&1; then
  useradd --system --user-group --home-dir "$browser_home" --shell /usr/sbin/nologin metaspesa-browser
fi
install -d -m 700 -o metaspesa-browser -g metaspesa-browser "$browser_home"
install -d -m 755 "$runner/test/release"
client_dir=$source_dir/../../apps/client
install -m 644 "$client_dir/playwright.release.config.ts" "$runner/playwright.release.config.ts"
install -m 644 "$client_dir/test/release/browser-gate.spec.ts" "$runner/test/release/browser-gate.spec.ts"
# Match the Firefox tooling pinned by the client lockfile.
npm install --prefix "$runner" --no-save --ignore-scripts --no-audit --no-fund @playwright/test@1.66.1
PLAYWRIGHT_BROWSERS_PATH="$runner/browsers" node "$runner/node_modules/@playwright/test/cli.js" install --with-deps firefox

install -m 644 "$source_dir/browser_gate.py" /usr/local/lib/metaspesa/browser_gate.py
install -m 644 "$source_dir/release_images.py" /usr/local/lib/metaspesa/release_images.py
install -m 644 "$source_dir/deployment.py" /usr/local/lib/metaspesa/deployment.py
install -m 644 "$source_dir/pull-release.py" /usr/local/lib/metaspesa/pull-release.py
install -m 644 "$source_dir/k3s/migration.yaml" /usr/local/lib/metaspesa/k3s/migration.yaml
install -m 644 "$source_dir/k3s/scrape-mercadona.yaml" /usr/local/lib/metaspesa/k3s/scrape-mercadona.yaml
install -m 644 "$source_dir/metaspesa-image-pull.service" /etc/systemd/system/metaspesa-image-pull.service
install -m 644 "$source_dir/metaspesa-image-pull.timer" /etc/systemd/system/metaspesa-image-pull.timer
systemctl daemon-reload
echo "After verifying the bootstrap release, follow the runbook to adopt it and start the timer."
