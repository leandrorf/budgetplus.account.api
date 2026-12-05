using Budgetplus.Accounts.Domain.Profiles;

namespace Budgetplus.Accounts.UnitTests;

/// <summary>PRF-1: perfil da pessoa (nome completo, CPF e moeda padrao).</summary>
public sealed class UserProfileTests
{
    private static readonly Guid Owner = Guid.NewGuid();
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-05T12:00:00Z");

    [Theory]
    [InlineData("529.982.247-25", "52998224725")]
    [InlineData("52998224725", "52998224725")]
    [InlineData(" 111.444.777-35 ", "11144477735")]
    [InlineData("390 533 447-05", "39053344705")]
    public void Cpf_Valid_IsNormalizedToDigits(string input, string expected) =>
        Assert.Equal(expected, Cpf.Normalize(input));

    [Theory]
    [InlineData("529.982.247-24")]   // segundo digito errado
    [InlineData("529.982.247-15")]   // primeiro digito errado
    [InlineData("111.111.111-11")]   // todos iguais passam na conta, mas nao sao CPF
    [InlineData("5299822472")]       // 10 digitos
    [InlineData("529982247250")]     // 12 digitos
    [InlineData("12.345.678/0001-95")] // CNPJ
    [InlineData("abc52998224725")]
    [InlineData("")]
    [InlineData(null)]
    public void Cpf_Invalid_IsRejected(string? input) => Assert.Null(Cpf.Normalize(input));

    [Fact]
    public void Create_WithNothing_DefaultsCurrencyToBrl()
    {
        var result = UserProfile.Create(Owner, null, null, null, Now);

        Assert.True(result.IsSuccess);
        Assert.Null(result.Value.FullName);
        Assert.Null(result.Value.Cpf);
        Assert.Equal("BRL", result.Value.DefaultCurrency);
        Assert.Equal(Now, result.Value.CreatedAtUtc);
        Assert.Equal(Now, result.Value.UpdatedAtUtc);
    }

    [Fact]
    public void Create_TrimsName_KeepsCpfDigits_UppercasesCurrency()
    {
        var result = UserProfile.Create(Owner, "  Maria da Silva  ", "529.982.247-25", " usd ", Now);

        Assert.True(result.IsSuccess);
        Assert.Equal("Maria da Silva", result.Value.FullName);
        Assert.Equal("52998224725", result.Value.Cpf);
        Assert.Equal("USD", result.Value.DefaultCurrency);
    }

    [Fact]
    public void Create_WithoutOwner_Fails() =>
        Assert.Equal("profile.owner_required", UserProfile.Create(Guid.Empty, null, null, null, Now).Error.Code);

    [Theory]
    [InlineData("profile.full_name_too_long", 201, null, null)]
    [InlineData("profile.cpf_invalid", 0, "123.456.789-00", null)]
    [InlineData("profile.currency_invalid", 0, null, "REAL")]
    [InlineData("profile.currency_invalid", 0, null, "R$1")]
    public void Create_Invalid_Fails(string code, int nameLength, string? cpf, string? currency)
    {
        var name = nameLength > 0 ? new string('a', nameLength) : null;

        Assert.Equal(code, UserProfile.Create(Owner, name, cpf, currency, Now).Error.Code);
    }

    [Fact]
    public void Create_NameAtTheLimit_IsAccepted() =>
        Assert.True(UserProfile.Create(Owner, new string('a', UserProfile.FullNameMaxLength), null, null, Now).IsSuccess);

    [Fact]
    public void Update_EmptyFields_ClearThem_AndCurrencyGoesBackToBrl()
    {
        var profile = UserProfile.Create(Owner, "Maria", "52998224725", "USD", Now).Value;
        var later = Now.AddDays(1);

        Assert.True(profile.Update(" ", "", null, later).IsSuccess);

        Assert.Null(profile.FullName);
        Assert.Null(profile.Cpf);
        Assert.Equal("BRL", profile.DefaultCurrency);
        Assert.Equal(Now, profile.CreatedAtUtc);
        Assert.Equal(later, profile.UpdatedAtUtc);
    }

    [Fact]
    public void Update_Invalid_ChangesNothing()
    {
        var profile = UserProfile.Create(Owner, "Maria", "52998224725", "USD", Now).Value;

        var result = profile.Update("Joana", "000.000.000-01", "EUR", Now.AddDays(1));

        Assert.Equal("profile.cpf_invalid", result.Error.Code);
        Assert.Equal("Maria", profile.FullName);
        Assert.Equal("52998224725", profile.Cpf);
        Assert.Equal("USD", profile.DefaultCurrency);
        Assert.Equal(Now, profile.UpdatedAtUtc);
    }
}
