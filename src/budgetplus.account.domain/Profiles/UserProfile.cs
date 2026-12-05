using Budgetplus.Accounts.Domain.Common;

namespace Budgetplus.Accounts.Domain.Profiles;

/// <summary>
/// PRF-1: perfil da pessoa, um por dono (a chave e o <c>sub</c> do token). E-mail e nome de exibicao ficam no provedor
/// de identidade; aqui so o que o app usa: nome completo, CPF e a moeda que vem marcada ao criar conta ou cartao.
/// Todos os campos sao opcionais.
/// </summary>
public sealed class UserProfile
{
    public const int FullNameMaxLength = 200;
    public const string DefaultCurrencyCode = "BRL";

    private UserProfile(Guid ownerUserId, DateTimeOffset createdAtUtc)
    {
        OwnerUserId = ownerUserId;
        DefaultCurrency = DefaultCurrencyCode;
        CreatedAtUtc = createdAtUtc;
        UpdatedAtUtc = createdAtUtc;
    }

    public Guid OwnerUserId { get; private set; }

    /// <summary>Nome civil, para o arquivo do contador e o imposto de renda.</summary>
    public string? FullName { get; private set; }

    /// <summary>Os 11 digitos, sem mascara.</summary>
    public string? Cpf { get; private set; }

    /// <summary>ISO 4217, em maiusculas.</summary>
    public string DefaultCurrency { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static Result<UserProfile> Create(
        Guid ownerUserId, string? fullName, string? cpf, string? defaultCurrency, DateTimeOffset nowUtc)
    {
        if (ownerUserId == Guid.Empty)
        {
            return Result.Failure<UserProfile>(Error.Validation("profile.owner_required", "Dono do perfil e obrigatorio."));
        }

        var profile = new UserProfile(ownerUserId, nowUtc);
        var update = profile.Update(fullName, cpf, defaultCurrency, nowUtc);
        return update.IsSuccess ? profile : Result.Failure<UserProfile>(update.Error);
    }

    /// <summary>Troca os tres campos de uma vez (campo vazio limpa; moeda vazia volta a BRL). Falha nao muda nada.</summary>
    public Result Update(string? fullName, string? cpf, string? defaultCurrency, DateTimeOffset nowUtc)
    {
        var name = string.IsNullOrWhiteSpace(fullName) ? null : fullName.Trim();
        if (name is { Length: > FullNameMaxLength })
        {
            return Result.Failure(Error.Validation(
                "profile.full_name_too_long", $"Nome completo deve ter no maximo {FullNameMaxLength} caracteres."));
        }

        string? cpfDigits = null;
        if (!string.IsNullOrWhiteSpace(cpf))
        {
            cpfDigits = Profiles.Cpf.Normalize(cpf);
            if (cpfDigits is null)
            {
                return Result.Failure(Error.Validation("profile.cpf_invalid", "CPF invalido."));
            }
        }

        var currency = string.IsNullOrWhiteSpace(defaultCurrency) ? DefaultCurrencyCode : defaultCurrency.Trim().ToUpperInvariant();
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper))
        {
            return Result.Failure(Error.Validation("profile.currency_invalid", "Moeda deve ter 3 letras (ISO 4217)."));
        }

        FullName = name;
        Cpf = cpfDigits;
        DefaultCurrency = currency;
        UpdatedAtUtc = nowUtc;
        return Result.Success();
    }
}
