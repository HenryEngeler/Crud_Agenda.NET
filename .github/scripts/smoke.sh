#!/usr/bin/env bash
# Teste de fumaça da stack Docker (docker compose up já executado), passando pelo nginx:
# SPA → cadastro → criação de contato → histórico gravado pelo Worker via RabbitMQ.
#   BASE=http://localhost:8080 .github/scripts/smoke.sh
set -euo pipefail

BASE="${BASE:-http://localhost:8080}"
json() { python3 -c "import sys, json; print(json.load(sys.stdin)$1)"; }

echo "→ SPA"
curl -sf "$BASE/login" | grep -q 'id="app"'

echo "→ cadastro"
email="smoke-$(date +%s)-$RANDOM@mail.com"
token=$(curl -sf -X POST "$BASE/api/auth/register" -H 'Content-Type: application/json' \
  -d "{\"name\":\"Teste Fumaça\",\"email\":\"$email\",\"password\":\"Senha123\"}" | json "['accessToken']")

echo "→ criação de contato"
id=$(curl -sf -X POST "$BASE/api/contacts" -H "Authorization: Bearer $token" -H 'Content-Type: application/json' \
  -d '{"name":"Ana Souza","email":"ana@mail.com","phone":"(11) 91234-5678","isFavorite":false}' | json "['id']")

echo "→ histórico (Worker)"
for _ in $(seq 1 30); do
  count=$(curl -sf "$BASE/api/contacts/$id/history" -H "Authorization: Bearer $token" | json ".__len__()")
  if [[ "$count" -ge 1 ]]; then
    echo "OK: contato $id com $count registro(s) de histórico"
    exit 0
  fi
  sleep 1
done

echo "Histórico não foi gravado em 30 s" >&2
exit 1
