using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace Budgetplus.Accounts.IntegrationTests.ConsumerContracts;

/// <summary>
/// O <c>state</c> do contrato, montado pela API: o dono tem uma conta PF com saldo inicial e um cartao com uma troca
/// de ciclo marcada para um mes futuro, e uma conta PJ com CNPJ; outra pessoa tem uma conta com um cartao. Os ids
/// preenchem os marcadores dos pedidos (<c>{cardId}</c>...).
/// </summary>
internal sealed class ProviderState
{
    private const string ServicePrefix = "service ";

    private readonly AccountsApiFactory _factory;
    private readonly Guid _owner;
    private readonly Dictionary<string, string> _values;

    private ProviderState(AccountsApiFactory factory, Guid owner, Dictionary<string, string> values)
    {
        _factory = factory;
        _owner = owner;
        _values = values;
    }

    public static async Task<ProviderState> CreateAsync(AccountsApiFactory factory)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        var owner = Guid.NewGuid();
        using var client = UserClient(factory, owner);
        var personal = await CreateAsync(client, "/accounts", new { name = "Conta PF", scope = "Personal" });
        await PutAsync(client, $"/accounts/{personal}/opening-balance", new { amount = 1234.56m, date = Iso(today.AddDays(-5)) });
        var business = await CreateAsync(client, "/accounts", new { name = "Conta PJ", scope = "Business", taxId = "11222333000181" });
        var card = await CreateAsync(client, "/credit-cards", new
        {
            accountId = personal, label = "Cartao PF", brand = "Visa", lastFourDigits = "1234", creditLimit = 5000, closingDay = 10, dueDay = 17,
        });
        // Daqui a tres meses: a lista de ciclos traz um com fromDueMonth preenchido, alem do da criacao (null).
        var later = new DateOnly(today.Year, today.Month, 1).AddMonths(3);
        await PutAsync(client, $"/credit-cards/{card}/cycle", new
        {
            closingDay = 25, dueDay = 5, fromDueMonth = later.ToString("yyyy-MM", CultureInfo.InvariantCulture),
        });

        var stranger = Guid.NewGuid();
        using var strangerClient = UserClient(factory, stranger);
        var strangerAccount = await CreateAsync(strangerClient, "/accounts", new { name = "Conta de outra pessoa", scope = "Personal" });
        var strangerCard = await CreateAsync(strangerClient, "/credit-cards", new
        {
            accountId = strangerAccount, label = "Outro", brand = "Visa", lastFourDigits = "9876", creditLimit = 1000, closingDay = 1, dueDay = 8,
        });

        return new ProviderState(factory, owner, new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ownerUserId"] = owner.ToString(),
            ["personalAccountId"] = personal,
            ["businessAccountId"] = business,
            ["cardId"] = card,
            ["strangerAccountId"] = strangerAccount,
            ["strangerCardId"] = strangerCard,
        });
    }

    /// <summary>O caminho do pedido com os ids do estado; marcador desconhecido e erro do contrato.</summary>
    public string Fill(string template)
    {
        var path = template;
        foreach (var (name, value) in _values)
        {
            path = path.Replace("{" + name + "}", value, StringComparison.Ordinal);
        }

        return path.Contains('{', StringComparison.Ordinal)
            ? throw new InvalidOperationException($"Marcador que o estado do provedor nao conhece em '{template}'.")
            : path;
    }

    /// <summary><c>user</c>: o dono do estado. <c>service escopo</c>: um servico com esse escopo.</summary>
    public HttpClient ClientFor(string auth)
    {
        if (auth == "user")
        {
            return UserClient(_factory, _owner);
        }
        if (!auth.StartsWith(ServicePrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Autenticacao desconhecida no contrato: '{auth}'.");
        }

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubHeader, Guid.NewGuid().ToString());
        client.DefaultRequestHeaders.Add(TestAuthHandler.ScopeHeader, auth[ServicePrefix.Length..]);
        return client;
    }

    private static HttpClient UserClient(AccountsApiFactory factory, Guid owner)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubHeader, owner.ToString());
        return client;
    }

    private static async Task<string> CreateAsync(HttpClient client, string path, object body)
    {
        using var response = await client.PostAsJsonAsync(path, body);
        await EnsureSuccessAsync(response, $"POST {path}");
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
    }

    private static async Task PutAsync(HttpClient client, string path, object body)
    {
        using var response = await client.PutAsJsonAsync(path, body);
        await EnsureSuccessAsync(response, $"PUT {path}");
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string step)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Estado do provedor, {step}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        }
    }

    private static string Iso(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
