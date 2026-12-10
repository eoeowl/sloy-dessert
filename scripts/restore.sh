#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
backup_dir="${1:?Укажите путь к резервной копии}"
[ -f "$backup_dir/data/sloy.db" ] && [ -d "$backup_dir/uploads" ] || { echo 'Неверная структура копии'; exit 1; }
[ "${2:-}" = '--replace' ] || { echo 'Восстановление заменит текущие данные. Сначала сделайте backup, затем передайте --replace.'; exit 1; }
docker compose stop web
# UID 1654 принадлежит пользователю app официального образа .NET 10.
docker compose run --rm --no-deps --user 0 --entrypoint sh web -c 'find /data -mindepth 1 -maxdepth 1 -exec rm -rf {} +; find /app/wwwroot/uploads -mindepth 1 -maxdepth 1 -exec rm -rf {} +'
container_id="$(docker compose ps -aq web)"
docker cp "$backup_dir/data/." "$container_id:/data/"
docker cp "$backup_dir/uploads/." "$container_id:/app/wwwroot/uploads/"
docker compose run --rm --no-deps --user 0 --entrypoint sh web -c 'chown -R app:app /data /app/wwwroot/uploads'
docker compose start web
