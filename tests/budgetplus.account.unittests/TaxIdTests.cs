using Budgetplus.Accounts.Domain.Accounts;

namespace Budgetplus.Accounts.UnitTests;

/// <summary>DT-3: CPF e CNPJ (numerico ou com letras) com os digitos verificadores conferidos.</summary>
public sealed class TaxIdTests
{
    [Theory]
    [InlineData("529.982.247-25", "52998224725", TaxIdKind.Cpf)]
    [InlineData("52998224725", "52998224725", TaxIdKind.Cpf)]
    [InlineData("11.222.333/0001-81", "11222333000181", TaxIdKind.Cnpj)]
    // O exemplo da Receita para o CNPJ alfanumerico.
    [InlineData("12.ABC.345/01DE-35", "12ABC34501DE35", TaxIdKind.Cnpj)]
    [InlineData("12abc34501de35", "12ABC34501DE35", TaxIdKind.Cnpj)]
    [InlineData(" 12 ABC 345 01DE 35 ", "12ABC34501DE35", TaxIdKind.Cnpj)]
    public void Create_AcceptsValidDocuments_WithOrWithoutMask_InUppercase(string input, string stored, TaxIdKind kind)
    {
        var result = TaxId.Create(input);

        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
        Assert.Equal((stored, kind), (result.Value.Value, result.Value.Kind));
    }

    [Theory]
    [InlineData("529.982.247-24")]
    [InlineData("11.222.333/0001-82")]
    [InlineData("12.ABC.345/01DE-36")]
    // A letra muda o calculo: o mesmo numero com outra letra nao fecha os verificadores.
    [InlineData("12.ABD.345/01DE-35")]
    [InlineData("111.111.111-11")]
    [InlineData("00.000.000/0000-00")]
    public void Create_RejectsWrongCheckDigits(string input)
    {
        var result = TaxId.Create(input);

        Assert.True(result.IsFailure);
        Assert.Equal("taxid.check_digits", result.Error.Code);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("5299822472A")]
    [InlineData("12.ABC.345/01DE-3X")]
    [InlineData("12.ABC.345/01DE-35!")]
    [InlineData("12.ÁBC.345/01DE-35")]
    public void Create_RejectsWhatIsNotACpfOrCnpj(string input)
    {
        var result = TaxId.Create(input);

        Assert.True(result.IsFailure);
        Assert.Equal("taxid.invalid", result.Error.Code);
    }
}
