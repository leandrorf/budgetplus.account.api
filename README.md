# budgetplus.account.api

Serviço de **contas e cartões** do BudgetPlus (controle de gastos PF e PJ): contas PF/PJ, cartões de crédito com
ciclo de fechamento e vencimento, o catálogo de meios de pagamento e o perfil da pessoa. .NET 10, arquitetura hexagonal, MySQL 8.4.

Saiu do monorepo de serviços [budgetplus.api](https://github.com/leandrorf/budgetplus.api) (pasta
`services/accounts`) para ter repositório, imagem e banco próprios ([ADR-0001](docs/adr/0001-repositorio-proprio.md)).
O front deste serviço vai ser o `budgetplus.account.web`, que só fala com esta API.

## Como é usado

A imagem `ghcr.io/leandrorf/budgetplus.account.api:<versão>` entra nos composes do `budgetplus.api` com a versão
fixada. Quem chama o serviço:

| Quem | Como |
|---|---|
| SPA (pelo gateway) | `/api/accounts/**`, `/api/credit-cards/**`, `/api/payment-methods`, `/api/banks`, com o token do usuário |
| `transactions` | confere conta e cartão com o token do usuário; escopo PF/PJ por `/internal/account-scopes` |
| `reporting` | cartões e contas de um dono por `/internal/credit-cards` e `/internal/accounts` |

## API

Todas as rotas exigem um JWT do provedor de identidade ([lrf.auth.api](https://github.com/leandrorf/lrf.auth.api))
com a audience `expense-tracking-api`. Toda consulta de usuário é filtrada pelo `sub` do token.

| Rota | Escopo |
|---|---|
| `GET/POST/PUT/DELETE /accounts/**` | leitura `expenses.read`, escrita `expenses.write` |
| `GET/POST/PUT/DELETE /credit-cards/**` | leitura `expenses.read`, escrita `expenses.write` |
| `GET /payment-methods` | `expenses.read` |
| `GET /banks` | `expenses.read`: catálogo de bancos do Banco Central (código COMPE, ISPB e nomes) |
| `PUT/DELETE /accounts/{id}/bank` | `expenses.write`: define, troca ou tira o banco da conta (`bankCode`) |
| `GET /profile/me` | `expenses.read`: o perfil de quem chama; sem perfil salvo, os valores padrão |
| `PUT /profile/me` | `expenses.write`: cria ou substitui o perfil (`fullName`, `cpf`, `defaultCurrency`) |
| `DELETE /accounts/me` | `expenses.write`: apaga todos os dados do usuário, perfil incluído |
| `GET /internal/account-scopes?ids=` | `accounts.scopes.read` (só token de serviço) |
| `GET /internal/credit-cards?ownerUserId=` | `accounts.cards.read` (só token de serviço) |
| `GET /internal/accounts?ownerUserId=` | `accounts.cards.read` (só token de serviço) |
| `GET /health/live`, `GET /health/ready` | público |

O gateway não expõe `/internal/**`. O perfil guarda só o que o app usa ([ADR-0002](docs/adr/0002-perfil-do-usuario.md));
e-mail e nome de exibição ficam no provedor de identidade.

O banco da conta é opcional e vem de um catálogo oficial embutido ([ADR-0004](docs/adr/0004-banco-da-conta.md)): a
lista de participantes do STR do Banco Central com código COMPE. Para atualizar a lista, rode
`node build/update-banks.mjs` e abra um PR com o `src/budgetplus.account.domain/Banks/banks.json` novo.

## Configuração

| Variável | Para quê |
|---|---|
| `ConnectionStrings__AccountsDb` | banco MySQL (`budgetplus_account`); as migrations rodam ao subir |
| `Database__MigrateOnStartup` | `false` tira as migrations da subida, quando um Job roda o `migrate` (padrão `true`) |
| `Jwt__Authority` | issuer público do provedor (o `iss` do token, com barra final) |
| `Jwt__MetadataAddress` | discovery do provedor pela rede interna (opcional) |
| `Jwt__Audience` | `expense-tracking-api` |
| `Cors__AllowedOrigins__0` | origem da SPA |
| `TimeZone` | fuso do "hoje" (padrão `America/Sao_Paulo`), o mesmo dos outros serviços |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | traces e métricas via OTLP (opcional) |

Argumentos que fazem a imagem executar uma tarefa e terminar, sem subir o servidor:
- `erase <id-do-usuário>`: apaga os dados de uma pessoa.
- `migrate`: aplica as migrations ([ADR-0003](docs/adr/0003-modo-so-migrar.md)).
- `wait-migrations`: espera o banco ficar sem migration pendente, por até 10 minutos; sai com 1 se o prazo acabar.

## Desenvolvimento

```bash
dotnet test budgetplus.account.api.slnx          # unitários e integração (EF InMemory, sem Docker)
BUDGETPLUS_MYSQL_TESTS=1 dotnet test budgetplus.account.api.slnx   # + categoria MySql (MySQL 8.4 pelo Testcontainers)

# o container de verdade contra MySQL 8.4, como no CI
docker compose -f tests/smoke/docker-compose.yml up -d --build
bash tests/smoke/check.sh
docker compose -f tests/smoke/docker-compose.yml down -v
```

## Versões

Cada tag `vX.Y.Z` publica `ghcr.io/leandrorf/budgetplus.account.api:X.Y.Z` (sem `latest`). Subir a versão no
BudgetPlus é um PR no `budgetplus.api` que troca a tag nos dois composes.
