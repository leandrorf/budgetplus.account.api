# ADR-0001: Repositório, imagem e banco próprios para o serviço de contas

- **Status:** aceito
- **Data:** 2026-12-05

## Contexto

O serviço de contas (`accounts`) vivia em `budgetplus.api/services/accounts`, junto com o gateway, o
`transactions` e o `reporting`, num só repositório, com build pelo compose a partir do código. Para o BudgetPlus
crescer como microserviços independentes, cada módulo passa a ter repositório, ciclo de versão, imagem e banco
próprios. O de contas é o primeiro; depois dele vem o seu front, `budgetplus.account.web`. A decisão do lado do
produto (composes, CI e docs do `budgetplus.api`) fica no ADR-0034 daquele repositório.

## Decisão

1. **Repositório `budgetplus.account.api`**, público, começando do zero (sem o histórico do monorepo). O código é o
   de `services/accounts` no momento da extração, com os mesmos testes.
2. **Nomes:** repositório, pastas e projetos em minúsculas, com o tipo do projeto no fim (`budgetplus.account.api`,
   `budgetplus.account.domain`...). Os namespaces seguem a convenção do .NET, em PascalCase:
   `Budgetplus.Accounts.*`, **no plural**. No singular (`Budgetplus.Account`), o namespace tem o mesmo nome da
   entidade `Account` e a esconde em todo o código abaixo dele (erro CS0118).
3. **Banco `budgetplus_account`**, em container MySQL 8.4 próprio.
4. **Imagem** `ghcr.io/leandrorf/budgetplus.account.api:X.Y.Z`, publicada pela tag `vX.Y.Z`, sem `latest`. Os
   composes fixam a versão, como já fazem com o provedor e a SPA.
5. **Contrato mantido:** rotas, a audience `expense-tracking-api`, os escopos e os endpoints `/internal/**` não
   mudam; o gateway, o `transactions` e o `reporting` só trocam o endereço. O nome do serviço na telemetria passa
   a ser `budgetplus.account.api`.
6. **CI** com `build & test` (zero avisos e nenhum pacote vulnerável), `docker image` e `container smoke` (a imagem
   contra MySQL real).

## Consequências

- Versão do serviço independente da dos outros; subir a versão é um PR de troca de tag nos composes.
- O banco `expense_accounts` não é renomeado no lugar: quem tem dados migra para `budgetplus_account` (o
  procedimento fica no `budgetplus.api`).
- Mudança de contrato passa a exigir PRs coordenados em dois repositórios.
- Pacotes e imagens base têm Dependabot próprio.
