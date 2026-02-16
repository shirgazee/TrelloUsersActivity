#!/bin/bash
set -euo pipefail

# ============================================
# Trello Monitor — Run via Docker
# Called by cron or manually from the project root
# ============================================

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$SCRIPT_DIR"

echo "--- Trello Monitor run at $(date -u '+%Y-%m-%d %H:%M:%S UTC') ---"

docker compose up --build --remove-orphans

echo "--- Finished at $(date -u '+%Y-%m-%d %H:%M:%S UTC') ---"
echo ""
