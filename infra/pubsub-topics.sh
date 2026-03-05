#!/usr/bin/env bash
# =============================================================================
# infra/pubsub-topics.sh
# Creates GCP Pub/Sub topics (one per Informix trigger event) and
# push subscriptions pointing to the EventHandler Cloud Run service.
#
# Prerequisites:
#   gcloud auth login && gcloud config set project $PROJECT_ID
# =============================================================================
set -euo pipefail

PROJECT_ID="${PROJECT_ID:-your-gcp-project-id}"
REGION="${REGION:-us-central1}"
EVENT_HANDLER_URL="${EVENT_HANDLER_URL:-https://informix-event-handler-xxxx-uc.a.run.app}"

# GCP Pub/Sub topics  (map 1:1 to former Informix trigger side-effects)
TOPICS=(
  "customer-inserted"          # replaces trg_customers_insert → sp_audit_insert
  "customer-delete-attempted"  # replaces trg_customers_delete → sp_guard_customer_delete
  "customer-status-changed"
  "order-placed"
  "order-items-added"          # replaces trg_order_items_after_insert → sp_sync_order_status
  "order-shipped"
  "inventory-updated"          # triggers reorder check
)

echo "Creating Pub/Sub topics in project: $PROJECT_ID"

for TOPIC in "${TOPICS[@]}"; do
  echo "  → Creating topic: $TOPIC"
  gcloud pubsub topics create "$TOPIC" \
    --project="$PROJECT_ID" \
    --quiet || echo "    (already exists, skipping)"

  # Push subscription — EventHandler URL receives POST with the Pub/Sub message
  SUB_NAME="${TOPIC}-sub"
  ENDPOINT="${EVENT_HANDLER_URL}/events/${TOPIC}"

  echo "  → Creating push subscription: $SUB_NAME → $ENDPOINT"
  gcloud pubsub subscriptions create "$SUB_NAME" \
    --topic="$TOPIC" \
    --push-endpoint="$ENDPOINT" \
    --ack-deadline=60 \
    --project="$PROJECT_ID" \
    --quiet || echo "    (already exists, skipping)"
done

echo ""
echo "Done! Pub/Sub topics and subscriptions created."
echo "Verify in GCP Console → Pub/Sub → Topics"
