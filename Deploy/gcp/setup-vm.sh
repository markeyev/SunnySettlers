#!/usr/bin/env bash
set -euo pipefail

# Bootstrap Ubuntu 24.04 VM to host Sunny Settlers ServerCoordinator + Linux Dedicated Server pool.
# Run on the VM (or via deploy-release.sh): sudo bash setup-vm.sh

INSTALL_DIR="/opt/sunnysettlers"
SERVICE_NAME="sunnysettlers-coordinator"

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

echo "Setup complete. Node: $(node -v). Directory: $INSTALL_DIR"
