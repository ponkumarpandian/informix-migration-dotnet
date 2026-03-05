#!/usr/bin/env bash
# =============================================================================
# infra/cloud-run-deploy.sh
# Builds Docker images for both Cloud Run services, pushes to Artifact Registry,
# and deploys to Cloud Run with env vars sourced from Secret Manager.
#
# Set these variables before running:
#   export PROJECT_ID=your-gcp-project-id
#   export REGION=us-central1
#   export INFORMIX_CONN_SECRET=projects/PROJECT/secrets/informix-conn/versions/latest
# =============================================================================
set -euo pipefail

PROJECT_ID="${PROJECT_ID:-your-gcp-project-id}"
REGION="${REGION:-us-central1}"
REGISTRY="${REGION}-docker.pkg.dev/${PROJECT_ID}/informix-migration"

# ---- Configure Docker to use gcloud credentials ----
gcloud auth configure-docker "${REGION}-docker.pkg.dev" --quiet

echo "==============================="
echo " Building & Deploying API"
echo "==============================="
cd "$(dirname "$0")/../src"

docker build \
  -f Api/Dockerfile \
  -t "${REGISTRY}/informix-api:latest" \
  .

docker push "${REGISTRY}/informix-api:latest"

gcloud run deploy informix-api \
  --image="${REGISTRY}/informix-api:latest" \
  --platform=managed \
  --region="${REGION}" \
  --project="${PROJECT_ID}" \
  --allow-unauthenticated \
  --port=8080 \
  --cpu=1 \
  --memory=512Mi \
  --min-instances=0 \
  --max-instances=10 \
  --set-env-vars="ASPNETCORE_ENVIRONMENT=Production" \
  --set-secrets="INFORMIX_CONN=informix-conn:latest,PUBSUB_PROJECT_ID=pubsub-project-id:latest"

echo ""
echo "==============================="
echo " Building & Deploying EventHandler"
echo "==============================="

docker build \
  -f EventHandler/Dockerfile \
  -t "${REGISTRY}/informix-event-handler:latest" \
  .

docker push "${REGISTRY}/informix-event-handler:latest"

gcloud run deploy informix-event-handler \
  --image="${REGISTRY}/informix-event-handler:latest" \
  --platform=managed \
  --region="${REGION}" \
  --project="${PROJECT_ID}" \
  --no-allow-unauthenticated \
  --port=8080 \
  --cpu=1 \
  --memory=256Mi \
  --min-instances=0 \
  --max-instances=5 \
  --set-env-vars="ASPNETCORE_ENVIRONMENT=Production"

echo ""
EVENT_HANDLER_URL=$(gcloud run services describe informix-event-handler \
  --platform=managed --region="${REGION}" --project="${PROJECT_ID}" \
  --format='value(status.url)')

echo "EventHandler URL: $EVENT_HANDLER_URL"
echo ""
echo "Next step: update EVENT_HANDLER_URL in pubsub-topics.sh and re-run it."
echo "Then run: eventarc-triggers.sh"
