# ADR-0002: Perfil do usuário no serviço de contas

- **Status:** aceito
- **Data:** 2026-12-05

## Contexto

O BudgetPlus não tinha onde guardar dados da pessoa além dos de login. O provedor de identidade (`lrf.auth.api`)
guarda o e-mail e o nome de exibição, que chega no token como `name`, e cuida de senha, MFA e passkeys. Telas como
o arquivo do Contador e o Imposto de renda pedem o nome civil e o CPF, e a criação de conta ou cartão começa sempre
pela mesma moeda.

## Decisão

1. **O perfil fica neste serviço**, numa tabela `user_profiles` com chave no `sub` do token: um perfil por pessoa,
   e só o dela é lido ou gravado. Login, senha, MFA e passkeys continuam no provedor.
2. **Três campos, todos opcionais:**
   - `fullName`: nome civil, até 200 caracteres, sem espaço nas pontas;
   - `cpf`: CPF com os dígitos verificadores conferidos, aceito com ou sem máscara e guardado só com os 11 dígitos;
   - `defaultCurrency`: código ISO 4217 de 3 letras, `BRL` por padrão.
3. **Fora por enquanto:** e-mail e nome de exibição (já estão no provedor), telefone (sem SMS nem WhatsApp), data de
   nascimento e endereço (nenhuma tela usa) e fuso por pessoa (o fuso é do servidor e vale para `transactions` e
   `reporting`). Entram quando houver uma função que os use.
4. **API:** `GET /profile/me` (`expenses.read`) responde sempre 200; sem perfil salvo, vêm os valores padrão e
   `updatedAtUtc` nulo. `PUT /profile/me` (`expenses.write`) cria no primeiro salvamento e depois substitui os três
   campos: campo ausente ou vazio é limpo, e moeda vazia volta a `BRL`. Erros: `profile.full_name_too_long`,
   `profile.cpf_invalid` e `profile.currency_invalid` (400).
5. **Exclusão:** o `DELETE /accounts/me` e o comando `erase` apagam o perfil junto, porque o `UserDataEraser` apaga
   toda tabela com dono.

## Consequências

- O CPF passa a ser guardado em dois lugares possíveis: no perfil e em cada conta PF. São usos diferentes: o do
  perfil identifica a pessoa, e o da conta, o titular dela. O front pode usar o do perfil para preencher a conta nova.
- O CPF é dado pessoal: não aparece em log e sai junto com a conta da pessoa.
- O gateway precisa da rota `/api/profile/**` (PR no `budgetplus.api`, junto com a troca da imagem).
