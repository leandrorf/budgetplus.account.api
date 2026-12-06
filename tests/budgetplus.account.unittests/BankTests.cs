using Budgetplus.Accounts.Domain.Accounts;
using Budgetplus.Accounts.Domain.Banks;

namespace Budgetplus.Accounts.UnitTests;

/// <summary>ADR-0004: catalogo de bancos do Banco Central e o banco da conta.</summary>
public sealed class BankTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

    [Fact]
    public void Catalog_HasTheOfficialList_WithUniqueThreeDigitCodes_InOrder()
    {
        var codes = BankCatalog.All.Select(b => b.Code).ToList();

        Assert.True(codes.Count > 100);
        Assert.All(codes, code => Assert.Matches("^[0-9]{3}$", code));
        Assert.Equal(codes.Count, codes.Distinct().Count());
        Assert.Equal(codes.Order(StringComparer.Ordinal), codes);
        Assert.Matches("^[0-9]{4}-[0-9]{2}-[0-9]{2}$", BankCatalog.DownloadedOn);
    }

    [Theory]
    [InlineData("001", "Banco do Brasil")]
    [InlineData("341", "ITAÚ")]
    [InlineData("260", "NU PAGAMENTOS")]
    [InlineData("077", "Inter")]
    public void Catalog_FindsWellKnownBanks(string code, string namePart)
    {
        var bank = BankCatalog.Find(code);

        Assert.NotNull(bank);
        Assert.Contains(namePart, bank.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Matches("^[0-9]{8}$", bank.Ispb);
    }

    [Fact]
    public void Create_WithBank_StoresTheCode_AcceptingItWithoutLeadingZeros()
    {
        var withZeros = Account.Create(Owner, "Itau", AccountScope.Personal, null, null, Now, "341");
        var withoutZeros = Account.Create(Owner, "Inter", AccountScope.Personal, null, null, Now, "77");
        var none = Account.Create(Owner, "Carteira", AccountScope.Personal, null, null, Now, "  ");

        Assert.Equal(("341", "077", (string?)null), (withZeros.Value.BankCode, withoutZeros.Value.BankCode, none.Value.BankCode));
    }

    [Theory]
    [InlineData("999", "account.bank_unknown")]
    [InlineData("1234", "account.bank_invalid")]
    [InlineData("34a", "account.bank_invalid")]
    public void Create_WithUnknownOrMalformedBank_Fails(string code, string error)
    {
        var result = Account.Create(Owner, "Conta", AccountScope.Personal, null, null, Now, code);

        Assert.Equal(error, result.Error.Code);
    }

    [Fact]
    public void SetBank_ChangesIt_ClearBank_RemovesIt_AndAnEmptyCodeIsRejected()
    {
        var account = Account.Create(Owner, "Conta", AccountScope.Personal, null, null, Now).Value;
        var later = Now.AddDays(1);

        Assert.True(account.SetBank("237", later).IsSuccess);
        Assert.Equal(("237", later), (account.BankCode, account.UpdatedAtUtc));
        Assert.Equal("account.bank_invalid", account.SetBank("", later).Error.Code);
        Assert.Equal("237", account.BankCode);

        account.ClearBank(later.AddDays(1));
        Assert.Null(account.BankCode);
    }
}
