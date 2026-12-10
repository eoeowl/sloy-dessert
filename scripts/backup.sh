#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
backup_dir="${1:-./backups}/$(date -u +%Y%m%dT%H%M%SZ)"
mkdir -p "$backup_dir"
# Остановка записи даёт согласованную копию SQLite, ключей и фотографий.
docker compose stop web
trap 'docker compose start web >/dev/null' EXIT
container_id="$(docker compose ps -aq web)"
[ -n "$container_id" ] || { echo 'Сначала создайте контейнер: docker compose up -d --build'; exit 1; }
docker cp "$container_id:/data/." "$backup_dir/data"
docker cp "$container_id:/app/wwwroot/uploads/." "$backup_dir/uploads"
chmod -R go-rwx "$backup_dir"
echo "Резервная копия: $backup_dir"
