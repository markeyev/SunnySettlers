#!/usr/bin/env bash
set -euo pipefail

# Deploy ServerCoordinator (and optional Linux Dedicated Server binary folder) to the GCP VM.
# Usage: ./deploy-release.sh <GCP_PROJECT_ID> [ZONE=us-central1-a] [LINUX_SERVER_DIR]

PROJECT_ID="${1:-${CLOUDSDK_CORE_PROJECT:-}}"
ZONE="${2:-us-central1-a}"
LINUX_SERVER_DIR="${3:-}"
VM_NAME="${VM_NAME:-sunnysettlers-coord}"
REPO_ROOT="$(cd "$(dirname "$0")/../.." && pwd)"

if [ -z "$PROJECT_ID" ]; then
  echo "Usage: $0 <GCP_PROJECT_ID> [ZONE=us-central1-a] [LINUX_SERVER_DIR]" >&2
  exit 1
fi

echo "Uploading coordinator to $VM_NAME..."
gcloud compute scp --recurse --project="$PROJECT_ID" --zone="$ZONE" \
  "$REPO_ROOT/ServerCoordinator/"* \
  "${VM_NAME}:/tmp/ss-coord-stage/" \
  --quiet

gcloud compute scp --project="$PROJECT_ID" --zone="$ZONE" \
  "$REPO_ROOT/Deploy/gcp/setup-vm.sh" \
  "$REPO_ROOT/Deploy/gcp/sunnysettlers-coordinator.service" \
  "${VM_NAME}:/tmp/" \
  --quiet

gcloud compute ssh "$VM_NAME" --project="$PROJECT_ID" --zone="$ZONE" --quiet --command \
  "sudo bash /tmp/setup-vm.sh && sudo cp -r /tmp/ss-coord-stage/* /opt/sunnysettlers/coordinator/ && rm -rf /tmp/ss-coord-stage"

if [ -n "$LINUX_SERVER_DIR" ] && [ -d "$LINUX_SERVER_DIR" ]; then
  echo "Uploading Linux Dedicated Server build from $LINUX_SERVER_DIR..."
  gcloud compute scp --recurse --project="$PROJECT_ID" --zone="$ZONE" \
    "$LINUX_SERVER_DIR/"* \
    "${VM_NAME}:/tmp/ss-server-stage/" \
    --quiet

  gcloud compute ssh "$VM_NAME" --project="$PROJECT_ID" --zone="$ZONE" --quiet --command \
    "sudo mkdir -p /opt/sunnysettlers/server && sudo cp -r /tmp/ss-server-stage/* /opt/sunnysettlers/server/ && sudo chmod +x /opt/sunnysettlers/server/SunnySettlers.x86_64 && rm -rf /tmp/ss-server-stage"
fi

gcloud compute ssh "$VM_NAME" --project="$PROJECT_ID" --zone="$ZONE" --quiet --command \
  "sudo systemctl restart sunnysettlers-coordinator && sudo systemctl status sunnysettlers-coordinator --no-pager"
