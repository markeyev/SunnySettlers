#!/usr/bin/env bash
set -euo pipefail

# Bootstrap Ubuntu 24.04 VM to host Sunny Settlers ServerCoordinator + Linux Dedicated Server pool.
# Run on the VM (or via deploy): sudo bash setup-vm.sh

INSTALL_DIR="/opt/sunnysettlers"
SERVICE_NAME="sunnysettlers-coordinator"

# Add 1 GB swapfile on e2-micro (1 GB RAM) to prevent OOM during bursts
if [ ! -f /swapfile ] && [ "$(swapon --show | wc -l)" -eq 0 ]; then
  fallocate -l 1G /swapfile || dd if=/dev/zero of=/swapfile bs=1M count=1024
  chmod 600 /swapfile
  mkswap /swapfile
  swapon /swapfile
  if ! grep -q '^/swapfile ' /etc/fstab; then
    echo '/swapfile none swap sw 0 0' >> /etc/fstab
  fi
fi

if ! command -v node >/dev/null 2>&1 || [ "$(node -v | sed 's/v//' | cut -d. -f1)" -lt 20 ]; then
  curl -fsSL https://deb.nodesource.com/setup_20.x | sudo -E bash -
  sudo apt-get install -y nodejs
fi

sudo mkdir -p "$INSTALL_DIR/coordinator/data" "$INSTALL_DIR/server"

if [ -f "/tmp/sunnysettlers-coordinator.service" ]; then
  sudo cp /tmp/sunnysettlers-coordinator.service "/etc/systemd/system/${SERVICE_NAME}.service"
  sudo systemctl daemon-reload
  sudo systemctl enable "$SERVICE_NAME"
fi

if ! command -v caddy >/dev/null 2>&1; then
  sudo apt-get update -qq
  sudo apt-get install -y -qq caddy
fi

if [ -f "/tmp/Caddyfile" ]; then
  sudo cp /tmp/Caddyfile /etc/caddy/Caddyfile
  sudo systemctl enable --now caddy
  sudo systemctl reload caddy
fi

echo "Setup complete. Node: $(node -v). Swap: $(free -m | awk '/Swap:/ {print $2}') MB. Dir: $INSTALL_DIR"
