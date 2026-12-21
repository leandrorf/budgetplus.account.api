namespace Budgetplus.Accounts.Domain.Accounts;

/// <summary>
/// DT-3: CNPJ numerico ou alfanumerico, com os dois digitos verificadores conferidos. Desde julho de 2026 a Receita
/// Federal emite CNPJ com letras (A a Z) nas 12 primeiras posicoes; as 2 ultimas, os verificadores, continuam
/// numeros. No calculo, cada caractere vale o codigo ASCII menos 48 (os digitos valem eles mesmos, A vale 17 e Z, 42),
/// com os mesmos pesos e o mesmo modulo 11 do CNPJ numerico, que e o caso particular sem letras.
/// </summary>
public static class Cnpj
{
    public const int Length = 14;

    private const int BaseLength = 12;

    private static readonly int[] FirstWeights = [5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];
    private static readonly int[] SecondWeights = [6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2];

    /// <summary>14 caracteres, sem mascara e em maiusculas: 12 letras ou digitos e 2 digitos.</summary>
    public static bool HasFormat(string value) =>
        value.Length == Length
        && value.Take(BaseLength).All(c => char.IsAsciiDigit(c) || char.IsAsciiLetterUpper(c))
        && value.Skip(BaseLength).All(char.IsAsciiDigit);

    /// <summary>No formato e com os dois verificadores certos. Todos os caracteres iguais nao e CNPJ.</summary>
    public static bool IsValid(string value) =>
        HasFormat(value)
        && value.Any(c => c != value[0])
        && CheckDigit(value, FirstWeights) == value[BaseLength] - '0'
        && CheckDigit(value, SecondWeights) == value[BaseLength + 1] - '0';

    private static int CheckDigit(string value, int[] weights)
    {
        var sum = 0;
        for (var i = 0; i < weights.Length; i++)
        {
            sum += (value[i] - '0') * weights[i];
        }

        var rest = sum % 11;
        return rest < 2 ? 0 : 11 - rest;
    }
}
