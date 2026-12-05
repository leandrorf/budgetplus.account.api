namespace Budgetplus.Accounts.Domain.Profiles;

/// <summary>PRF-1: CPF com os dois digitos verificadores conferidos. Aceita com ou sem mascara.</summary>
public static class Cpf
{
    public const int Length = 11;

    /// <summary>Os 11 digitos do CPF, ou nulo se o texto nao for um CPF valido.</summary>
    public static string? Normalize(string? input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Any(c => !char.IsAsciiDigit(c) && c is not ('.' or '-' or ' ')))
        {
            return null;
        }

        var digits = new string(input.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length != Length || digits.All(d => d == digits[0]))
        {
            return null;
        }

        return CheckDigit(digits, 9) == digits[9] - '0' && CheckDigit(digits, 10) == digits[10] - '0' ? digits : null;
    }

    private static int CheckDigit(string digits, int count)
    {
        var sum = 0;
        for (var i = 0; i < count; i++)
        {
            sum += (digits[i] - '0') * (count + 1 - i);
        }

        var rest = sum * 10 % 11;
        return rest == 10 ? 0 : rest;
    }
}
