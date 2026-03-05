#!/bin/bash
# =============================================================================
# docker/informix-init/01_init.sh
#
# Runs ONCE on first container creation:
#   1. Sources the Informix environment (adds dbaccess to PATH)
#   2. Waits for the Informix engine to be ready
#   3. Creates migration_db database
#   4. Loads schema (tables + indexes)
#   5. Loads seed data  (no stored procedures or triggers)
# =============================================================================

set -euo pipefail

# Source Informix environment so that dbaccess and other tools are on PATH
# shellcheck disable=SC1091
source /opt/ibm/scripts/informix_inf.env

echo "====================================="
echo " Informix DB Init Script Starting..."
echo "====================================="

# Wait for Informix engine to accept connections
echo "Waiting for Informix to become ready..."
until echo "SELECT tabid FROM systables WHERE tabid=1;" | dbaccess sysmaster - > /dev/null 2>&1; do
  echo "  ...not ready yet, sleeping 5s"
  sleep 5
done
echo "Informix is ready!"

# Create the database with log mode so transactions work
if ! echo "DATABASE migration_db;" | dbaccess - - > /dev/null 2>&1; then
  echo "Creating database migration_db..."
  echo "CREATE DATABASE migration_db WITH LOG;" | dbaccess sysmaster -
  echo "Database created."
else
  echo "Database migration_db already exists, skipping creation."
fi

DB="migration_db"

echo ""
echo "Loading schema (tables + indexes)..."
dbaccess $DB /docker-entrypoint-initdb.d/sql/01_schema.sql
echo "  [OK] 01_schema.sql"

echo "Loading seed data..."
dbaccess $DB /docker-entrypoint-initdb.d/sql/05_seed_data.sql
echo "  [OK] 05_seed_data.sql"

echo ""
echo "====================================="
echo " Database initialisation complete!"
echo " Database : migration_db"
echo " Host     : localhost:9088"
echo " User     : informix"
echo " Password : in4mix"
echo "====================================="
