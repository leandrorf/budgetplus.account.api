using System.Net.Http.Json;
using System.Text.Json;

namespace Budgetplus.Accounts.IntegrationTests.ConsumerContracts;

/// <summary>
/// DT-5 (ADR-0039 do budgetplus.api): cada chamada que o <c>transactions</c> e o <c>reporting</c> fazem a este servico
/// responde o que eles leem. O contrato e deles (<c>contracts/budgetplus.account.api.json</c>, no budgetplus.api): para
/// tirar ou mudar um campo que esta la, primeiro eles param de le-lo e o tiram do contrato.
/// </summary>
[Trait("Category", "Contract")]
public sealed class ConsumerContractTests(AccountsApiFactory factory) : IClassFixture<AccountsApiFactory>
{
    private const string Get = "GET ";

    private readonly AccountsApiFactory _factory = factory;

    public static TheoryData<string> Interactions()
    {
        var data = new TheoryData<string>();
        foreach (var id in ConsumerContract.InteractionIds())
        {
            data.Add(id);
        }

        return data;
    }

    [ContractTheory]
    [MemberData(nameof(Interactions))]
    public async Task Interaction_AnswersWhatTheConsumersRead(string interactionId)
    {
        var interaction = ConsumerContract.Interaction(interactionId);
        var request = interaction.GetProperty("request").GetString()!;
        Assert.StartsWith(Get, request, StringComparison.Ordinal);

        var state = await ProviderState.CreateAsync(_factory);
        using var client = state.ClientFor(interaction.GetProperty("auth").GetString()!);
        using var response = await client.GetAsync(state.Fill(request[Get.Length..]));

        Assert.Equal(interaction.GetProperty("status").GetInt32(), (int)response.StatusCode);
        if (interaction.TryGetProperty("body", out var body))
        {
            var actual = await response.Content.ReadFromJsonAsync<JsonElement>();
            var problems = ConsumerContract.Mismatches(actual, body);
            if (problems.Count > 0)
            {
                Assert.Fail($"{request} nao responde o que os consumidores leem:{Environment.NewLine}"
                    + string.Join(Environment.NewLine, problems));
            }
        }
    }

    // Sem isto, uma conferencia que nao enxergasse nada passaria em todas as interacoes.
    [Fact]
    public void TheCheck_CatchesMissingFields_WrongTypes_NullsAndEmptyLists()
    {
        var expected = Json("""[ { "id": "uuid", "scope": "enum(Personal,Business)", "taxId": "string?", "dueDay": "integer" } ]""");

        var problems = ConsumerContract.Mismatches(
            Json("""[ { "id": "nao-e-uuid", "scope": "Outro", "taxId": null, "dueDay": null } ]"""), expected);

        Assert.Contains(problems, p => p.StartsWith("$[0].id:", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("$[0].scope:", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("$[0].dueDay:", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.StartsWith("$[].taxId: so veio null", StringComparison.Ordinal));
        Assert.Contains(ConsumerContract.Mismatches(Json("""[ { "id": "8b1f8f5e-4f7c-4c45-9b1a-0f0d7d3c1a2b" } ]"""), expected),
            p => p.StartsWith("$[0].scope: falta", StringComparison.Ordinal));
        Assert.Contains(ConsumerContract.Mismatches(Json("[]"), expected), p => p.StartsWith("$: lista vazia", StringComparison.Ordinal));
    }

    private static JsonElement Json(string text)
    {
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }
}
