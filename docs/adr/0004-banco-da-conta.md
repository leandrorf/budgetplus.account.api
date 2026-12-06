# ADR-0004: Banco da conta, pelo catálogo do Banco Central

- **Status:** aceito
- **Data:** 2026-12-06

## Contexto

A conta tem nome, escopo PF/PJ, CPF ou CNPJ, moeda e saldo informado, mas não diz a que banco pertence. Quem tem
várias contas (Itaú, Nubank, a conta PJ no Inter) só distingue uma da outra pelo nome que digitou. O dono do produto
pediu um cadastro de bancos para vincular à conta.

Há três jeitos de ter a lista de bancos:

1. **Catálogo oficial:** a lista de instituições do Banco Central, só para leitura, como o catálogo de meios de
   pagamento.
2. **Catálogo oficial com nome livre** para o que não estiver nele.
3. **Cadastro de cada pessoa:** cada uma cria os próprios bancos, com nome livre.

O Banco Central publica os participantes do STR
(`https://www.bcb.gov.br/content/estabilidadefinanceira/str1/ParticipantesSTR.csv`), com o ISPB, o código COMPE e os
nomes de cada instituição. Em 2026-12-06 eram 473 instituições, 463 delas com código COMPE de três dígitos. Estão
nela os bancos e as instituições de pagamento que as pessoas usam (Banco do Brasil 001, Itaú 341, Nubank 260,
Inter 077, C6 336, Mercado Pago 323, PicPay 380, Sicoob 756).

## Decisão

Decisões do dono do produto em 2026-12-06:

1. **Catálogo oficial, só para leitura** (opção 1): sem duplicatas nem erros de digitação, e cada banco já vem com
   código e nome oficiais.
2. **Só o banco.** Agência e número da conta ficam de fora, por ora: são mais um dado da pessoa para guardar e
   proteger, e nenhuma tela os usa. Podem entrar depois, por exemplo para a declaração do imposto de renda.
3. **Opcional.** As contas que já existem ficam sem banco até alguém editar, e uma conta como "Carteira" não tem
   banco.

Como fica:

- **Catálogo:** o `banks.json` embutido no domínio, gerado pelo `build/update-banks.mjs` a partir do CSV do Banco
  Central. Entram as instituições com código COMPE de três dígitos. Sem tabela no banco: o catálogo é o mesmo para
  todos e muda só com uma versão nova da imagem. A lista muda pouco (banco novo, fusão): o script roda quando alguém
  sentir falta de um banco, e o arquivo novo entra por PR.
- **Conta:** guarda só o código COMPE (`bank_code char(3)`, nulo sem banco). O código é aceito com ou sem os zeros à
  esquerda (`77` é o `077`) e precisa estar no catálogo. Uma conta com um código que depois sair do catálogo continua
  com ele, só sem o nome.
- **API:**
  - `GET /banks` (`expenses.read`): o catálogo em ordem de código, com `code`, `ispb`, `name` e `shortName`;
  - `POST /accounts` aceita `bankCode` (opcional);
  - `PUT /accounts/{id}/bank` (`{ "bankCode": "341" }`) define ou troca, e `DELETE /accounts/{id}/bank` tira
    (`expenses.write`, só na conta de quem chama);
  - a conta passa a trazer `bankCode` e `bankName` em toda leitura, inclusive no `/internal/accounts`;
  - erros (400): `account.bank_invalid` (não são até 3 dígitos) e `account.bank_unknown` (fora do catálogo).

## Consequências

- O gateway já manda `/api/**` para este serviço: `/api/banks` funciona sem mudar o gateway. O `reporting` recebe os
  campos novos no `/internal/accounts` e os ignora.
- O nome do banco é o do Banco Central, nem sempre bonito (`ITAÚ UNIBANCO S.A.`, `NU PAGAMENTOS S.A. - INSTITUIÇÃO
  DE PAGAMENTO`). O front mostra o código junto, e `shortName` serve onde o espaço for curto.
- Não há dado pessoal novo: o banco da conta sai junto com ela na exclusão da pessoa.
- Uma instituição que não esteja na lista do STR (corretora pequena, banco de fora) não pode ser escolhida. Se fizer
  falta, a opção 2 (nome livre) entra depois sem mudar o que já foi gravado.
