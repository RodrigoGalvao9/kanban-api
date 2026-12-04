#!/usr/bin/env bash
set -Eeuo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
project="kanban-api-smoke-$$"

# Use a per-run port so the smoke test does not need the development port 5049.
if [[ -z "${KANBAN_API_PORT:-}" ]]; then
  KANBAN_API_PORT=$((52000 + $$ % 10000))
fi
export KANBAN_API_PORT

compose=(docker compose --project-name "$project" --file "$repo_root/compose.yaml")
cleanup() {
  "${compose[@]}" down --volumes --remove-orphans >/dev/null 2>&1 || true
}
trap cleanup EXIT

cd "$repo_root"
docker compose version >/dev/null

echo "Construindo a imagem do container..."
"${compose[@]}" build --no-cache api

echo "Iniciando a API na porta $KANBAN_API_PORT..."
"${compose[@]}" up -d --force-recreate api

curl --silent --fail "http://127.0.0.1:${KANBAN_API_PORT}/api/v1/quadros" >/dev/null

url="http://127.0.0.1:${KANBAN_API_PORT}/openapi/v1.json"
deadline=$((SECONDS + 60))
while (( SECONDS < deadline )); do
  if response="$(curl --silent --show-error --fail "$url" 2>/dev/null)" && grep -q '"openapi"' <<<"$response"; then
	echo "Container smoke test passou: entrypoint executável, API iniciou e OpenAPI respondeu."
	exit 0
  fi
  sleep 1
done

echo "ERRO: a API não ficou pronta em até 60 segundos: $url" >&2
"${compose[@]}" logs --no-color api >&2 || true
exit 1
