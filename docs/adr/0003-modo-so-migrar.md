# ADR-0003: Modo "só migrar"

- **Status:** aceito
- **Data:** 2026-12-06

## Contexto

O serviço aplica as migrations ao subir (`Database.MigrateAsync()` no `Program.cs`). No Kubernetes
([ADR-0036 do budgetplus.api](https://github.com/leandrorf/budgetplus.api/blob/main/docs/adr/0036-execucao-em-kubernetes.md),
decisão 6), várias réplicas subindo juntas tentariam migrar ao mesmo tempo. O `transactions` e o `reporting` já têm
um modo para isso, e o chart do `budgetplus.api` roda as migrations num Job. Este serviço ainda sobe com uma réplica
só, porque migra ao subir.

## Decisão

1. **`migrate`:** com esse argumento, a imagem aplica as migrations e termina, sem subir o servidor. É o que o Job
   do chart roda antes da versão nova.
2. **`wait-migrations`:** com esse argumento, a imagem espera até o banco não ter migration pendente, por no máximo 10
   minutos, e termina. Sai com 0 quando fica pronto e com 1 quando o prazo acaba. É o init container das réplicas,
   que assim só sobem depois do Job.
3. **`Database__MigrateOnStartup=false`:** a API sobe sem mexer no banco. Sem a variável, a API migra ao subir como
   antes, então o compose não muda.
4. **Mesmo código do `transactions` e do `reporting`:** a classe `MigrateCommand` é a mesma, como já acontece com o
   `EraseCommand` do ADR-0031.

## Consequências

- O smoke do container (`tests/smoke`) sobe como no Kubernetes:
  - o `migrate` aplica as migrations no MySQL de verdade, com o `wait-migrations` rodando junto;
  - a API sobe com a migration desligada e encontra as tabelas.
- O chart do `budgetplus.api` só passa a usar o modo depois de uma versão nova da imagem e da troca da tag. Até lá, o
  account continua com uma réplica e migrando ao subir.
- O EF Core 10 também pega uma trava no banco antes de migrar, uma segunda defesa se dois `migrate` rodarem juntos.
