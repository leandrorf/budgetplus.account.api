# CLAUDE.md — budgetplus.account.api

Serviço de contas, cartões e meios de pagamento do BudgetPlus: .NET 10, arquitetura hexagonal, MySQL 8.4. Saiu do
`budgetplus.api` (`services/accounts`) para ter repositório, imagem e banco próprios
([ADR-0001](docs/adr/0001-repositorio-proprio.md)). Trabalha junto com:

| Repositório | Papel |
|---|---|
| `budgetplus.api` | demais serviços, gateway, composes, infra, backlog e ADRs do produto; usa a imagem deste |
| `budgetplus.web` | SPA atual |
| `budgetplus.account.web` | front futuro deste serviço; só fala com esta API |
| `lrf.auth.api` | provedor OAuth2/OIDC que emite os tokens |

Os repositórios ficam clonados lado a lado na mesma pasta. O backlog do produto continua em
`budgetplus.api/docs/backlog.md`.

## Estrutura

- `src/budgetplus.account.{domain,application,infrastructure,api}` e `tests/budgetplus.account.{unittests,integrationtests}`.
- Pastas e projetos em minúsculas com o tipo no fim (`budgetplus.account.api`); namespaces em PascalCase, no
  plural: `Budgetplus.Accounts.*` (no singular, o namespace esconderia a entidade `Account`; ADR-0001).
- `tests/smoke/`: o container contra MySQL real (job `container smoke` do CI).
- `docs/adr/`: decisões deste serviço.

## Comandos

```bash
dotnet test budgetplus.account.api.slnx
BUDGETPLUS_MYSQL_TESTS=1 dotnet test budgetplus.account.api.slnx   # inclui a categoria MySql (Docker), como o CI
dotnet build budgetplus.account.api.slnx -c Release -warnaserror   # o CI não aceita aviso
docker compose -f tests/smoke/docker-compose.yml up -d --build && bash tests/smoke/check.sh
```

Os testes de integração usam EF InMemory, que não roda migrations nem respeita precisão de decimal, o tipo das
colunas de data (`datetime(6)`, `date`) ou a FK em cascata. Os da categoria `MySql`
(`tests/budgetplus.account.integrationtests/MySql`) conferem isso num MySQL 8.4 do Testcontainers, só com
`BUDGETPLUS_MYSQL_TESTS=1` (o CI define; sem a variável, são pulados). Regra nova de banco (índice, collation,
decimal, tipo de coluna) ganha um teste ali; mudança que vai além disso continua pedindo o smoke com o container.

## Regras do repositório

- **Tudo por PR para o `main`**; o Claude não faz merge. Merge é squash, com título `<tipo>: <descrição> (#N)`.
- **Antes de apagar uma branch**, confira que o PR está `MERGED` (`gh pr view N --json state`), mesmo que o dono
  diga que já mergeou.
- **Commits** em Conventional Commits, em português e sem acento no título.
- **Docs e ADRs em português.**
- **Contrato estável:** rotas, a audience `expense-tracking-api` e os escopos `expenses.read`, `expenses.write`,
  `accounts.scopes.read` e `accounts.cards.read` são usados pelo gateway, `transactions` e `reporting`. Mudança
  neles pede PR coordenado no `budgetplus.api`. O que o `transactions` e o `reporting` leem das respostas está no
  contrato deles (`budgetplus.api/contracts/budgetplus.account.api.json`, ADR-0039 de lá), conferido aqui pelos testes
  da categoria `Contract` (`tests/budgetplus.account.integrationtests/ConsumerContracts`): para tirar ou mudar um
  campo que está lá, primeiro sai do contrato.
- **Isolamento por dono:** toda consulta de dado de usuário filtra pelo `sub` do token; `/internal/**` só para
  tokens de serviço (o gateway bloqueia).
- **Excluir conta:** dado novo de usuário entra no `DELETE /accounts/me` e no comando `erase`.
- **Sem bibliotecas pagas;** MySQL pelo provider da Oracle (`MySql.EntityFrameworkCore`). Versões de pacote só no
  `Directory.Packages.props`.
- **Versão nova** = tag `vX.Y.Z` anotada no `main` (`git tag -a vX.Y.Z -m "vX.Y.Z: ..."`), que publica a imagem;
  depois, PR no `budgetplus.api` trocando a tag nos dois composes.

## Windows (Git Bash)

Use `MSYS_NO_PATHCONV=1` ao passar valores como `TZ=America/Sao_Paulo` a programas Windows.
