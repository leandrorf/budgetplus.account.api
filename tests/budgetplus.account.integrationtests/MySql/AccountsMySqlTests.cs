using Budgetplus.Accounts.Domain.Accounts;
using Budgetplus.Accounts.Domain.Cards;
using Budgetplus.Accounts.Domain.Profiles;
using Budgetplus.Accounts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Budgetplus.Accounts.IntegrationTests.MySql;

/// <summary>
/// O que o EF InMemory nao confere: migrations no MySQL 8.4 do provider da Oracle, precisao de decimal, os
/// conversores de data (DateTimeOffset em UTC, DateOnly) e a cascata dos ciclos do cartao.
/// </summary>
[Trait("Category", "MySql")]
[Collection(MySqlCollection.Name)]
public sealed class AccountsMySqlTests(MySqlDatabase database) : IClassFixture<MySqlDatabase>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = DateOnly.FromDateTime(Now.UtcDateTime);

    [MySqlFact]
    public async Task Migrations_ApplyOnMySql84_AndMatchTheModel()
    {
        await using var db = database.NewContext();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.False(db.Database.HasPendingModelChanges(), "O modelo mudou sem migration nova.");
    }

    [MySqlFact]
    public async Task Amounts_KeepTheCents_UpToTheLargestValueOfEachRule()
    {
        var owner = Guid.NewGuid();
        // decimal(18,2): o limite do cartao vai ate o maior valor da coluna; o saldo inicial, ate o teto do dominio.
        const decimal largestLimit = 9_999_999_999_999_999.99m;
        var largestBalance = -(Account.OpeningBalanceMaxAbs - 0.01m);

        Guid accountId, smallCardId, largeCardId;
        await using (var db = database.NewContext())
        {
            var account = NewAccount(owner);
            Assert.True(account.SetOpeningBalance(largestBalance, Today, Today, Now).IsSuccess);
            var small = NewCard(owner, account.Id, 0.10m);
            var large = NewCard(owner, account.Id, largestLimit);
            db.AddRange(account, small, large);
            await db.SaveChangesAsync();
            (accountId, smallCardId, largeCardId) = (account.Id, small.Id, large.Id);
        }

        await using (var db = database.NewContext())
        {
            var account = await db.Accounts.SingleAsync(a => a.Id == accountId);
            Assert.Equal(largestBalance, account.OpeningBalance);
            Assert.Equal(Today, account.OpeningBalanceOn);
            Assert.Equal(0.10m, (await db.CreditCards.SingleAsync(c => c.Id == smallCardId)).CreditLimit);
            Assert.Equal(largestLimit, (await db.CreditCards.SingleAsync(c => c.Id == largeCardId)).CreditLimit);
        }
    }

    [MySqlFact]
    public async Task Instants_AreStoredInUtc_AndComeBackAsTheSameMoment()
    {
        // datetime(6) guarda ate o microssegundo; um horario de Brasilia (-03:00) volta como o mesmo instante em UTC.
        var brasilia = new DateTimeOffset(2026, 12, 21, 21, 30, 15, 123, TimeSpan.FromHours(-3)).AddTicks(4_560);
        var owner = Guid.NewGuid();

        await using (var db = database.NewContext())
        {
            db.Add(UserProfile.Create(owner, "Ana", null, "BRL", brasilia).Value);
            await db.SaveChangesAsync();
        }

        await using (var db = database.NewContext())
        {
            var profile = await db.UserProfiles.SingleAsync(p => p.OwnerUserId == owner);
            Assert.Equal(brasilia, profile.CreatedAtUtc);
            Assert.Equal(TimeSpan.Zero, profile.CreatedAtUtc.Offset);
            Assert.Equal(new DateTime(2026, 12, 22, 0, 30, 15, 123, DateTimeKind.Utc).AddTicks(4_560), profile.CreatedAtUtc.UtcDateTime);

            // O filtro por instante vai ao banco ja em UTC.
            Assert.True(await db.UserProfiles.AnyAsync(p => p.OwnerUserId == owner && p.CreatedAtUtc == brasilia));
        }
    }

    [MySqlFact]
    public async Task CardCycleChanges_RoundTripAsDates_AndLeaveWithTheCard()
    {
        var owner = Guid.NewGuid();
        var neighbour = Guid.NewGuid();
        var fromDueMonth = new DateOnly(2027, 3, 1);

        Guid cardId;
        await using (var db = database.NewContext())
        {
            var account = NewAccount(owner);
            var card = NewCard(owner, account.Id, 5_000m);
            Assert.True(card.ChangeCycle(10, 17, fromDueMonth, Today, Now).IsSuccess);
            var neighbourAccount = NewAccount(neighbour);
            var neighbourCard = NewCard(neighbour, neighbourAccount.Id, 1_000m);
            Assert.True(neighbourCard.ChangeCycle(20, 27, fromDueMonth, Today, Now).IsSuccess);
            db.AddRange(account, card, neighbourAccount, neighbourCard);
            await db.SaveChangesAsync();
            cardId = card.Id;
        }

        await using (var db = database.NewContext())
        {
            var card = await db.CreditCards.SingleAsync(c => c.Id == cardId);
            Assert.Equal(
                new[] { new CardCycleTerm(null, 5, 12), new CardCycleTerm(fromDueMonth, 10, 17) },
                card.Cycles.Terms);
        }

        await using (var db = database.NewContext())
        {
            // A conta e o cartao; os ciclos saem com o cartao (colecao owned, FK em cascata).
            Assert.Equal(2, await new UserDataEraser(db).EraseAsync(owner, CancellationToken.None));
        }

        await using (var db = database.NewContext())
        {
            Assert.False(await db.CreditCards.AnyAsync(c => c.OwnerUserId == owner));
            Assert.Equal(0, await CycleRowsAsync(db, cardId));
            var neighbourCard = await db.CreditCards.SingleAsync(c => c.OwnerUserId == neighbour);
            Assert.Equal(new CardCycleTerm(fromDueMonth, 20, 27), neighbourCard.Cycles.Terms[1]);
        }
    }

    /// <summary>Conta as linhas do cartao em <c>card_cycles</c> direto na tabela: nenhum ciclo orfao fica para tras.</summary>
    private static Task<int> CycleRowsAsync(AccountsDbContext db, Guid cardId) =>
        db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM card_cycles WHERE card_id = {0}", cardId.ToString())
            .SingleAsync();

    private static Account NewAccount(Guid owner) =>
        Account.Create(owner, "Conta corrente", AccountScope.Personal, null, "BRL", Now).Value;

    private static CreditCard NewCard(Guid owner, Guid accountId, decimal limit) =>
        CreditCard.Create(owner, accountId, "Cartao", "Visa", "1234", limit, 5, 12, Now).Value;
}
