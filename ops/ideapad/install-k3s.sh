#!/bin/sh
# Fresh single-server Debian installation. Leave Compose and Serve untouched.
set -eu
test "$(id -u)" = 0 || { echo "Run with sudo" >&2; exit 1; }
if command -v k3s >/dev/null || test -e /etc/rancher/k3s/config.yaml; then
    echo "Existing K3s installation or configuration. Inspect it before proceeding." >&2
    exit 1
fi

source_dir=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
installer=$(mktemp)
trap 'rm -f "$installer"' EXIT
curl -fsSL https://get.k3s.io -o "$installer"

install -D -m 644 "$source_dir/k3s/private.nft" /etc/metaspesa/private.nft
nft -f /etc/metaspesa/private.nft
install -d /etc/systemd/system/k3s.service.d
cat >/etc/systemd/system/k3s.service.d/private.conf <<'EOF'
[Service]
ExecStartPre=/usr/sbin/nft -f /etc/metaspesa/private.nft
EOF

sh "$installer" server --disable traefik --disable servicelb --disable metrics-server \
    --secrets-encryption --kubelet-arg=fail-swap-on=false
node="node/$(hostname | tr '[:upper:]' '[:lower:]')"
k3s kubectl wait --for=create "$node" --timeout=5m
k3s kubectl wait --for=condition=Ready "$node" --timeout=5m
k3s kubectl -n kube-system wait --for=create deployment/local-path-provisioner --timeout=5m
k3s kubectl -n kube-system rollout status deployment/local-path-provisioner --timeout=5m
