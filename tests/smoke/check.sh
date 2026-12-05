#!/usr/bin/env bash
# Verificacoes do smoke do container (tests/smoke/docker-compose.yml ja no ar).
set -euo pipefail
base="${ACCOUNT_BASE_URL:-http://localhost:5082}"
falhas=0

confere() { # descricao, status esperado, metodo, caminho
  local got
  got=$(curl -s -o /dev/null -w '%{http_code}' -X "$3" "$base$4")
  if [ "$got" = "$2" ]; then echo "  ok   $1 ($3 $4 -> $got)"; else echo "  FALHA $1 ($3 $4 -> $got, esperado $2)"; falhas=$((falhas+1)); fi
}

echo "smoke: $base"
confere "processo vivo"                       200 GET    /health/live
confere "banco pronto (migrations aplicadas)" 200 GET    /health/ready
confere "contas exigem token"                 401 GET    /accounts
confere "cartoes exigem token"                401 GET    /credit-cards
confere "exclusao de dados exige token"       401 DELETE /accounts/me
confere "rotas internas exigem token"         401 GET    /internal/accounts

# A tabela de historico do EF prova que as migrations rodaram no MySQL de verdade.
tabelas=$(docker compose -f "$(dirname "$0")/docker-compose.yml" exec -T account-db \
  mysql -uaccount -psmoke -N -e 'SHOW TABLES' budgetplus_account 2>/dev/null)
echo "$tabelas" | sed 's/^/  tabela: /'
if grep -qx '__EFMigrationsHistory' <<<"$tabelas"; then echo "  ok   migrations no MySQL"; else echo "  FALHA migrations no MySQL"; falhas=$((falhas+1)); fi

[ "$falhas" -eq 0 ] || { echo "smoke: $falhas falha(s)"; exit 1; }
echo "smoke: tudo certo"
