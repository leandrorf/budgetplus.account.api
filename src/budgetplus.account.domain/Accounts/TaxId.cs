using Budgetplus.Accounts.Domain.Common;
using Budgetplus.Accounts.Domain.Profiles;

namespace Budgetplus.Accounts.Domain.Accounts;

public enum TaxIdKind
{
    Cpf = 0,
    Cnpj = 1
}

/// <summary>
/// Value object de documento fiscal brasileiro: CPF (11 digitos) ou CNPJ (14 caracteres; DT-3: com letras nas 12
/// primeiras posicoes, como a Receita emite desde julho de 2026). Aceita com ou sem mascara e com letra minuscula;
/// guarda sem a mascara e em maiusculas. Confere os digitos verificadores (DT-3).
/// </summary>
public sealed class TaxId : IEquatable<TaxId>
{
    private TaxId(string value, TaxIdKind kind)
    {
        Value = value;
        Kind = kind;
    }

    public string Value { get; }

    public TaxIdKind Kind { get; }

    public static Result<TaxId> Create(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return Result.Failure<TaxId>(Error.Validation("taxid.empty", "O documento e obrigatorio."));
        }

        var text = new string(input.Where(c => c is not ('.' or '-' or '/' or ' ')).ToArray()).ToUpperInvariant();

        if (text.Length == Cpf.Length && text.All(char.IsAsciiDigit))
        {
            return Cpf.Normalize(text) is { } cpf ? new TaxId(cpf, TaxIdKind.Cpf) : CheckDigitsFailure();
        }

        if (Cnpj.HasFormat(text))
        {
            return Cnpj.IsValid(text) ? new TaxId(text, TaxIdKind.Cnpj) : CheckDigitsFailure();
        }

        return Result.Failure<TaxId>(Error.Validation(
            "taxid.invalid",
            "Documento invalido: use um CPF (11 digitos) ou um CNPJ (14 caracteres, com letras ou nao, e os 2 ultimos digitos)."));
    }

    public static TaxId FromTrusted(string value) =>
        new(value, value.Length == Cnpj.Length ? TaxIdKind.Cnpj : TaxIdKind.Cpf);

    public bool Equals(TaxId? other) => other is not null && Value == other.Value;

    public override bool Equals(object? obj) => obj is TaxId other && Equals(other);

    public override int GetHashCode() => Value.GetHashCode(StringComparison.Ordinal);

    public override string ToString() => Value;

    private static Result<TaxId> CheckDigitsFailure() =>
        Result.Failure<TaxId>(Error.Validation(
            "taxid.check_digits", "CPF ou CNPJ com digito verificador errado: confira o numero."));
}
