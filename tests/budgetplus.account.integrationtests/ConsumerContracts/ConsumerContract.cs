using System.Globalization;
using System.Text.Json;

namespace Budgetplus.Accounts.IntegrationTests.ConsumerContracts;

/// <summary>
/// DT-5 (ADR-0039 do budgetplus.api): o contrato que o <c>transactions</c> e o <c>reporting</c> escreveram para este
/// servico (<c>contracts/budgetplus.account.api.json</c>, no budgetplus.api) e a conferencia do lado do provedor: a
/// resposta tem cada campo que eles leem, com o tipo do contrato.
/// </summary>
internal static class ConsumerContract
{
    /// <summary>Caminho do arquivo (o CI baixa do main do budgetplus.api). Sem ela, o do budgetplus.api clonado ao lado.</summary>
    public const string EnvironmentVariable = "BUDGETPLUS_ACCOUNT_CONTRACT";

    public static readonly string? FilePath = Locate();

    private static readonly Lazy<JsonElement> Root = new(() =>
    {
        using var document = JsonDocument.Parse(File.ReadAllText(FilePath!));
        return document.RootElement.Clone();
    });

    public static IEnumerable<string> InteractionIds() => FilePath is null
        ? []
        : Root.Value.GetProperty("interactions").EnumerateArray().Select(i => i.GetProperty("id").GetString()!);

    public static JsonElement Interaction(string id) =>
        Root.Value.GetProperty("interactions").EnumerateArray().Single(i => i.GetProperty("id").GetString() == id);

    /// <summary>
    /// O que falta ou nao bate na resposta. Uma lista precisa vir com itens, e cada item e conferido. Um campo que
    /// pode vir null precisa vir preenchido ao menos uma vez, senao o tipo dele nao foi conferido.
    /// </summary>
    public static List<string> Mismatches(JsonElement actual, JsonElement expected)
    {
        var problems = new List<string>();
        var nullable = new HashSet<string>(StringComparer.Ordinal);
        var filled = new HashSet<string>(StringComparer.Ordinal);
        Match(actual, expected, "$", "$", problems, nullable, filled);
        problems.AddRange(nullable
            .Where(field => !filled.Contains(field))
            .Order(StringComparer.Ordinal)
            .Select(field => $"{field}: so veio null; o estado do provedor precisa preencher o campo para o tipo ser conferido"));
        return problems;
    }

    // 'where' tem os indices das listas (para achar o item); 'field' nao tem (para juntar os itens).
    private static void Match(
        JsonElement actual, JsonElement expected, string where, string field,
        List<string> problems, HashSet<string> nullable, HashSet<string> filled)
    {
        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                if (actual.ValueKind != JsonValueKind.Object)
                {
                    problems.Add($"{where}: esperava um objeto, veio {actual.ValueKind}");
                    return;
                }
                foreach (var property in expected.EnumerateObject())
                {
                    if (!actual.TryGetProperty(property.Name, out var value))
                    {
                        problems.Add($"{where}.{property.Name}: falta na resposta");
                        continue;
                    }
                    Match(value, property.Value, $"{where}.{property.Name}", $"{field}.{property.Name}", problems, nullable, filled);
                }
                return;
            case JsonValueKind.Array:
                if (actual.ValueKind != JsonValueKind.Array)
                {
                    problems.Add($"{where}: esperava uma lista, veio {actual.ValueKind}");
                    return;
                }
                if (actual.GetArrayLength() == 0)
                {
                    problems.Add($"{where}: lista vazia; o estado do provedor precisa trazer itens para conferir");
                    return;
                }
                var index = 0;
                foreach (var item in actual.EnumerateArray())
                {
                    Match(item, expected[0], $"{where}[{index}]", $"{field}[]", problems, nullable, filled);
                    index++;
                }
                return;
            default:
                var spec = FieldSpec.Parse(expected.GetString()!);
                if (spec.Nullable)
                {
                    nullable.Add(field);
                }
                if (actual.ValueKind == JsonValueKind.Null)
                {
                    if (!spec.Nullable)
                    {
                        problems.Add($"{where}: veio null e o contrato nao aceita");
                    }
                    return;
                }
                filled.Add(field);
                if (!Fits(spec, actual))
                {
                    problems.Add($"{where}: o contrato diz {expected.GetString()}, veio {actual.GetRawText()}");
                }
                return;
        }
    }

    private static bool Fits(FieldSpec spec, JsonElement value) => spec.Kind switch
    {
        "uuid" => value.ValueKind == JsonValueKind.String && Guid.TryParse(value.GetString(), out _),
        "string" => value.ValueKind == JsonValueKind.String,
        "enum" => value.ValueKind == JsonValueKind.String && spec.Values.Contains(value.GetString()!),
        "date" => value.ValueKind == JsonValueKind.String && IsDate(value.GetString()!),
        "month" => value.ValueKind == JsonValueKind.String && IsDate(value.GetString() + "-01"),
        "integer" => value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _),
        "number" => value.ValueKind == JsonValueKind.Number,
        "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
        _ => false,
    };

    private static bool IsDate(string text) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private static string? Locate()
    {
        var configured = Environment.GetEnvironmentVariable(EnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return File.Exists(configured)
                ? configured
                : throw new FileNotFoundException($"{EnvironmentVariable} aponta para um arquivo que nao existe.", configured);
        }

        // Os repositorios ficam clonados lado a lado: ../budgetplus.api/contracts.
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "budgetplus.account.api.slnx")))
            {
                var sibling = Path.GetFullPath(
                    Path.Combine(folder.FullName, "..", "budgetplus.api", "contracts", "budgetplus.account.api.json"));
                return File.Exists(sibling) ? sibling : null;
            }
        }

        return null;
    }
}

/// <summary>
/// Tipo de um campo no contrato: <c>uuid</c>, <c>string</c>, <c>integer</c>, <c>number</c>, <c>boolean</c>,
/// <c>date</c> (aaaa-mm-dd), <c>month</c> (aaaa-mm) ou <c>enum(A,B)</c>; com <c>?</c> no fim, pode vir null.
/// </summary>
internal sealed record FieldSpec(string Kind, bool Nullable, IReadOnlyList<string> Values)
{
    private static readonly string[] Kinds = ["uuid", "string", "integer", "number", "boolean", "date", "month"];

    public static FieldSpec Parse(string spec)
    {
        var nullable = spec.EndsWith('?');
        var core = nullable ? spec[..^1] : spec;
        if (core.StartsWith("enum(", StringComparison.Ordinal) && core.EndsWith(')') && core.Length > "enum()".Length)
        {
            return new FieldSpec("enum", nullable, core["enum(".Length..^1].Split(','));
        }

        return Kinds.Contains(core)
            ? new FieldSpec(core, nullable, [])
            : throw new InvalidDataException($"Tipo desconhecido no contrato: '{spec}'.");
    }
}

/// <summary>Teoria do contrato: pulada quando o arquivo nao esta nem na variavel nem no budgetplus.api ao lado.</summary>
public sealed class ContractTheoryAttribute : TheoryAttribute
{
    public ContractTheoryAttribute()
    {
        if (ConsumerContract.FilePath is null)
        {
            Skip = $"Contrato dos consumidores nao encontrado: defina {ConsumerContract.EnvironmentVariable} "
                + "ou clone o budgetplus.api ao lado deste repositorio.";
        }
    }
}
