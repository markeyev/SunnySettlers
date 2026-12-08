#!/usr/bin/env bash
set -euo pipefail

# Provision an Always Free e2-micro (or paid e2-small) Compute Engine VM for Sunny Settlers.
# Usage: ./provision-vm.sh <GCP_PROJECT_ID> [ZONE=us-central1-a] [MACHINE_TYPE=e2-micro]

PROJECT_ID="${1:-${CLOUDSDK_CORE_PROJECT:-}}"
ZONE="${2:-us-central1-a}"
MACHINE_TYPE="${3:-e2-micro}"
VM_NAME="${VM_NAME:-sunnysettlers-coord}"
NETWORK_TAG="sunnysettlers-server"

if [ -z "$PROJECT_ID" ]; then
  echo "Usage: $0 <GCP_PROJECT_ID> [ZONE=us-central1-a] [MACHINE_TYPE=e2-micro]" >&2
  exit 1
fi

echo "Provisioning $VM_NAME ($MACHINE_TYPE) in $PROJECT_ID ($ZONE)..."

if ! gcloud compute firewall-rules describe sunnysettlers-coordinator-http --project="$PROJECT_ID" >/dev/null 2>&1; then
  gcloud compute firewall-rules create sunnysettlers-coordinator-http \
    --project="$PROJECT_ID" \
    --direction=INGRESS \
    --action=ALLOW \
    --rules=tcp:8080 \
    --source-ranges=0.0.0.0/0 \
    --target-tags="$NETWORK_TAG" \
    --quiet
fi

if ! gcloud compute firewall-rules describe sunnysettlers-coordinator-https --project="$PROJECT_ID" >/dev/null 2>&1; then
  gcloud compute firewall-rules create sunnysettlers-coordinator-https \
    --project="$PROJECT_ID" \
    --direction=INGRESS \
    --action=ALLOW \
    --rules=tcp:80,443 \
    --source-ranges=0.0.0.0/0 \
    --target-tags="$NETWORK_TAG" \
    --quiet
fi

if ! gcloud compute firewall-rules describe sunnysettlers-dedicated-udp --project="$PROJECT_ID" >/dev/null 2>&1; then
  gcloud compute firewall-rules create sunnysettlers-dedicated-udp \
    --project="$PROJECT_ID" \
    --direction=INGRESS \
    --action=ALLOW \
    --rules=udp:7777-7796 \
    --source-ranges=0.0.0.0/0 \
    --target-tags="$NETWORK_TAG" \
    --quiet
fi

if ! gcloud compute instances describe "$VM_NAME" --project="$PROJECT_ID" --zone="$ZONE" >/dev/null 2>&1; then
  gcloud compute instances create "$VM_NAME" \
    --project="$PROJECT_ID" \
    --zone="$ZONE" \
    --machine-type="$MACHINE_TYPE" \
    --image-family=ubuntu-2404-lts-amd64 \
    --image-project=ubuntu-os-cloud \
    --boot-disk-type=pd-standard \
    --boot-disk-size=30GB \
    --tags="$NETWORK_TAG" \
    --quiet
fi

EXTERNAL_IP=$(gcloud compute instances describe "$VM_NAME" \
  --project="$PROJECT_ID" \
  --zone="$ZONE" \
  --format='get(networkInterfaces[0].accessConfigs[0].natIP)' \
  --quiet)

echo ""
echo "VM ready!"
echo "External IP: $EXTERNAL_IP"
echo "Players enter Server URL: http://$EXTERNAL_IP:8080"
