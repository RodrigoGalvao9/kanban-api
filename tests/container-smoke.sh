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

base="http://127.0.0.1:${KANBAN_API_PORT}/api/v1"
json=(-H "Content-Type: application/json")
email="smoke@kanban.test"
senha="senha-de-smoke-123"

falhar() {
  echo "ERRO: $1" >&2
  "${compose[@]}" logs --no-color >&2 || true
  exit 1
}

# Pronta = o login responde 401 a uma conta inexistente. Isso prova que a API subiu, que as migrations
# foram aplicadas e que ela consegue consultar o Postgres (o login lê a tabela de usuários).
deadline=$((SECONDS + 90))
pronta=0
while (( SECONDS < deadline )); do
  codigo="$(curl --silent --output /dev/null --write-out '%{http_code}' -X POST "${json[@]}" \
    -d "{\"email\":\"$email\",\"senha\":\"x\"}" "$base/auth/entrar" || true)"
  if [[ "$codigo" == "401" ]]; then
    pronta=1
    break
  fi
  sleep 1
done
(( pronta == 1 )) || falhar "a API não ficou pronta em até 90 segundos: $base"

curl --silent --show-error --fail -X POST "${json[@]}" \
  -d "{\"email\":\"$email\",\"senha\":\"$senha\"}" "$base/auth/registrar" >/dev/null \
  || falhar "o cadastro de um usuário falhou"

resposta="$(curl --silent --show-error --fail -X POST "${json[@]}" \
  -d "{\"email\":\"$email\",\"senha\":\"$senha\"}" "$base/auth/entrar")" \
  || falhar "o login falhou"
token="$(sed -E 's/.*"accessToken"[[:space:]]*:[[:space:]]*"([^"]+)".*/\1/' <<<"$resposta")"
[[ -n "$token" && "$token" != "$resposta" ]] || falhar "o login não devolveu um token"

# Sem token a API tem de recusar; com token, listar os quadros tem de funcionar
codigo="$(curl --silent --output /dev/null --write-out '%{http_code}' "$base/quadros" || true)"
[[ "$codigo" == "401" ]] || falhar "listar quadros sem token devia dar 401, deu $codigo"

lista="$(curl --silent --show-error --fail -H "Authorization: Bearer $token" "$base/quadros")" \
  || falhar "listar quadros com token falhou"
grep -q '^\[' <<<"$lista" || falhar "a listagem de quadros não devolveu uma lista: $lista"

echo "Container smoke test passou: migrations aplicadas, login funcionando e rotas protegidas."
