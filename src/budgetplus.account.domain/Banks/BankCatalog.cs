using System.Text.Json;

namespace Budgetplus.Accounts.Domain.Banks;

/// <summary>Instituicao do catalogo: codigo COMPE (3 digitos), ISPB e os nomes oficiais do Banco Central.</summary>
public sealed record Bank(string Code, string Ispb, string Name, string ShortName);

/// <summary>
/// ADR-0004: catalogo oficial de bancos, so para leitura, como o de meios de pagamento. Vem do banks.json embutido,
/// gerado pelo build/update-banks.mjs a partir da lista de participantes do STR do Banco Central. A conta guarda so o
/// codigo COMPE; o nome sai daqui.
/// </summary>
public static class BankCatalog
{
    private static readonly Lazy<Catalog> Loaded = new(Load);

    /// <summary>Os bancos em ordem de codigo.</summary>
    public static IReadOnlyList<Bank> All => Loaded.Value.Banks;

    /// <summary>Quando a lista foi baixada do Banco Central (yyyy-MM-dd).</summary>
    public static string DownloadedOn => Loaded.Value.DownloadedOn;

    /// <summary>O banco do codigo, ou nulo se o codigo nao esta no catalogo.</summary>
    public static Bank? Find(string? code) =>
        code is not null && Loaded.Value.ByCode.TryGetValue(code, out var bank) ? bank : null;

    private sealed record Catalog(IReadOnlyList<Bank> Banks, IReadOnlyDictionary<string, Bank> ByCode, string DownloadedOn);

    private sealed record CatalogFile(string DownloadedOn, List<Bank> Banks);

    private static Catalog Load()
    {
        using var stream = typeof(BankCatalog).Assembly.GetManifestResourceStream("Budgetplus.Accounts.Domain.Banks.banks.json")
            ?? throw new InvalidOperationException("O catalogo de bancos (banks.json) nao esta embutido no assembly.");
        var file = JsonSerializer.Deserialize<CatalogFile>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("O catalogo de bancos (banks.json) esta vazio.");
        var banks = file.Banks.OrderBy(b => b.Code, StringComparer.Ordinal).ToArray();
        return new Catalog(banks, banks.ToDictionary(b => b.Code, StringComparer.Ordinal), file.DownloadedOn);
    }
}
