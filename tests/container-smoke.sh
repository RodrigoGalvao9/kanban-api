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

echo "Validando o entrypoint dentro da imagem..."
"${compose[@]}" run --rm --no-deps --entrypoint /bin/sh api -ec '
  test -x /app/docker-entrypoint.sh
  test "$(head -n 1 /app/docker-entrypoint.sh)" = "#!/bin/sh"
  sh -n /app/docker-entrypoint.sh
  if od -An -t x1 /app/docker-entrypoint.sh | grep -q '0d'; then
	echo "ERRO: docker-entrypoint.sh ainda contém CRLF" >&2
	exit 1
  fi
'

echo "Iniciando a API na porta $KANBAN_API_PORT..."
"${compose[@]}" up -d --force-recreate api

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
