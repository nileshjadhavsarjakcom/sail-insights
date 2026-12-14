#!/usr/bin/env bash
# Creates and seeds the SailInsights database. Used by docker compose; safe to run once.
set -euo pipefail
SQLCMD=${SQLCMD:-/opt/mssql-tools18/bin/sqlcmd}
HOST=${DB_HOST:-sqlserver}
ARGS=(-S "$HOST" -U sa -P "$SA_PASSWORD" -C -b)

echo "Waiting for SQL Server..."
for i in {1..60}; do
  "$SQLCMD" "${ARGS[@]}" -Q "SELECT 1" >/dev/null 2>&1 && break
  sleep 2
done

if "$SQLCMD" "${ARGS[@]}" -h -1 -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID('SailInsights') IS NULL THEN 0 ELSE 1 END" | grep -q 1; then
  echo "SailInsights already exists; skipping seed."
  exit 0
fi

"$SQLCMD" "${ARGS[@]}" -i /database/000_create_database.sql
for f in 001_bi_metadata_schema.sql 002_booking_warehouse.sql 003_seed_metadata.sql 004_seed_reports_dashboards.sql; do
  echo "Running $f"
  "$SQLCMD" "${ARGS[@]}" -d SailInsights -i "/database/$f"
done
"$SQLCMD" "${ARGS[@]}" -d SailInsights -i /database/005_readonly_login.sql \
  -v QUERY_PASSWORD="$QUERY_PASSWORD" APP_PASSWORD="$APP_PASSWORD"
echo "Database ready."
