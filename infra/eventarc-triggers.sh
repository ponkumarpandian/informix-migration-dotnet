#!/usr/bin/env bash
# =============================================================================
# infra/eventarc-triggers.sh
# Wires each GCP Pub/Sub topic to the EventHandler Cloud Run service via Eventarc.
# Eventarc delivers events as CloudEvents (HTTP POST) to the EventHandler URL.
#
# Run AFTER cloud-run-deploy.sh has deployed informix-event-handler.
# =============================================================================
set -euo pipefail

PROJECT_ID="${PROJECT_ID:-your-gcp-project-id}"
REGION="${REGION:-us-central1}"
SERVICE_ACCOUNT="${SERVICE_ACCOUNT:-informix-eventarc-sa@${PROJECT_ID}.iam.gserviceaccount.com}"

# Fetch the EventHandler Cloud Run URL automatically
EVENT_HANDLER_SERVICE="informix-event-handler"
EVENT_HANDLER_URL=$(gcloud run services describe "$EVENT_HANDLER_SERVICE" \
  --platform=managed --region="$REGION" --project="$PROJECT_ID" \
  --format='value(status.url)')

echo "EventHandler URL: $EVENT_HANDLER_URL"
echo ""

# ---- Create a dedicated service account for Eventarc if needed ----
gcloud iam service-accounts create informix-eventarc-sa \
  --project="$PROJECT_ID" \
  --display-name="Informix Eventarc Invoker" \
  --quiet 2>/dev/null || true

# Grant Cloud Run Invoker role (required for Eventarc → Cloud Run)
gcloud projects add-iam-policy-binding "$PROJECT_ID" \
  --member="serviceAccount:${SERVICE_ACCOUNT}" \
  --role="roles/run.invoker" \
  --quiet

# ---- Create Eventarc triggers: Pub/Sub topic → EventHandler endpoints ----
declare -A TRIGGER_MAP=(
  ["customer-inserted"]="customer-inserted"
  ["customer-delete-attempted"]="customer-delete-attempted"
  ["customer-status-changed"]="customer-status-changed"
  ["order-placed"]="order-placed"
  ["order-items-added"]="order-items-added"
  ["order-shipped"]="order-shipped"
  ["inventory-updated"]="inventory-updated"
)

for TOPIC in "${!TRIGGER_MAP[@]}"; do
  EVENT_PATH="${TRIGGER_MAP[$TOPIC]}"
  TRIGGER_NAME="trigger-${TOPIC}"

  echo "Creating Eventarc trigger: $TRIGGER_NAME"
  gcloud eventarc triggers create "$TRIGGER_NAME" \
    --location="$REGION" \
    --project="$PROJECT_ID" \
    --event-filters="type=google.cloud.pubsub.topic.v1.messagePublished" \
    --event-filters="topic=projects/${PROJECT_ID}/topics/${TOPIC}" \
    --destination-run-service="$EVENT_HANDLER_SERVICE" \
    --destination-run-region="$REGION" \
    --destination-run-path="/events/${EVENT_PATH}" \
    --service-account="$SERVICE_ACCOUNT" \
    --quiet || echo "  (trigger may already exist, skipping)"
done

echo ""
echo "All Eventarc triggers created."
echo "Verify: GCP Console → Eventarc → Triggers"
echo ""
echo "Full event flow:"
echo "  .NET API write → GcpPubSubPublisher → Pub/Sub topic"
echo "  → Eventarc trigger → Cloud Run EventHandler POST /events/{type}"
