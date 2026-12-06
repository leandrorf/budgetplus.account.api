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
confere "perfil exige token"                  401 GET    /profile/me
confere "catalogo de bancos exige token"      401 GET    /banks

# A tabela de historico do EF prova que as migrations rodaram no MySQL de verdade.
tabelas=$(docker compose -f "$(dirname "$0")/docker-compose.yml" exec -T account-db \
  mysql -uaccount -psmoke -N -e 'SHOW TABLES' budgetplus_account 2>/dev/null)
echo "$tabelas" | sed 's/^/  tabela: /'
for t in __EFMigrationsHistory accounts credit_cards card_cycles user_profiles; do
  if grep -qx "$t" <<<"$tabelas"; then echo "  ok   tabela $t no MySQL"; else echo "  FALHA tabela $t no MySQL"; falhas=$((falhas+1)); fi
done

# ADR-0004: a coluna do banco da conta, da migration AccountBank.
coluna=$(docker compose -f "$(dirname "$0")/docker-compose.yml" exec -T account-db \
  mysql -uaccount -psmoke -N -e "SHOW COLUMNS FROM accounts LIKE 'bank_code'" budgetplus_account 2>/dev/null)
if grep -q '^bank_code' <<<"$coluna"; then echo "  ok   coluna accounts.bank_code no MySQL"; else echo "  FALHA coluna accounts.bank_code no MySQL"; falhas=$((falhas+1)); fi

[ "$falhas" -eq 0 ] || { echo "smoke: $falhas falha(s)"; exit 1; }
echo "smoke: tudo certo"
