#!/usr/bin/env bash
set -Eeuo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
project="kanban-api-smoke-$$"

# Use a per-run port so the smoke test does not need the development port 5049.
if [[ -z "${KANBAN_API_PORT:-}" ]]; then
  KANBAN_API_PORT=$((52000 + $$ % 10000))
fi
export KANBAN_API_PORT

# Senha descartável: o banco do smoke test some junto com o volume ao final.
export POSTGRES_PASSWORD="${POSTGRES_PASSWORD:-smoke$(date +%s)$$}"
export JWT_KEY="${JWT_KEY:-chave-de-smoke-test-nao-use-em-producao-$(date +%s)$$}"

compose=(docker compose --project-name "$project" --file "$repo_root/compose.yaml")
cleanup() {
  "${compose[@]}" down --volumes --remove-orphans >/dev/null 2>&1 || true
}
trap cleanup EXIT

cd "$repo_root"
docker compose version >/dev/null

echo "Construindo as imagens (migrator e API)..."
"${compose[@]}" build --no-cache migrator api

echo "Iniciando Postgres, migrator e API (porta $KANBAN_API_PORT)..."
"${compose[@]}" up -d --force-recreate api

# Em Production o OpenAPI não é exposto; uma listagem de quadros prova que a API subiu,
# que as migrations foram aplicadas e que ela conversa com o Postgres.
url="http://127.0.0.1:${KANBAN_API_PORT}/api/v1/quadros"
deadline=$((SECONDS + 90))
while (( SECONDS < deadline )); do
  if response="$(curl --silent --show-error --fail "$url" 2>/dev/null)" && grep -q '^\[' <<<"$response"; then
    echo "Container smoke test passou: migrations aplicadas e API respondeu."
    exit 0
  fi
  sleep 1
done

echo "ERRO: a API não ficou pronta em até 90 segundos: $url" >&2
"${compose[@]}" logs --no-color >&2 || true
exit 1
