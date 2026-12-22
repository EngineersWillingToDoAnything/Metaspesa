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
install -m 644 "$source_dir/release_images.py" /usr/local/lib/metaspesa/release_images.py
install -m 644 "$source_dir/deployment.py" /usr/local/lib/metaspesa/deployment.py
install -m 644 "$source_dir/pull-release.py" /usr/local/lib/metaspesa/pull-release.py
install -m 644 "$source_dir/k3s/migration.yaml" /usr/local/lib/metaspesa/k3s/migration.yaml
install -m 644 "$source_dir/k3s/scrape-mercadona.yaml" /usr/local/lib/metaspesa/k3s/scrape-mercadona.yaml
install -m 644 "$source_dir/metaspesa-image-pull.service" /etc/systemd/system/metaspesa-image-pull.service
install -m 644 "$source_dir/metaspesa-image-pull.timer" /etc/systemd/system/metaspesa-image-pull.timer
systemctl daemon-reload
echo "After verifying the bootstrap release, follow the runbook to adopt it and start the timer."
