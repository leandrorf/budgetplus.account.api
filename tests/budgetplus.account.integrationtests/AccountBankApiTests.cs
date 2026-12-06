using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Budgetplus.Accounts.IntegrationTests;

/// <summary>
/// ADR-0004: catalogo de bancos (<c>GET /banks</c>) e o banco da conta (na criacao e em
/// <c>PUT/DELETE /accounts/{id}/bank</c>), devolvido com o nome em toda leitura da conta.
/// </summary>
public sealed class AccountBankApiTests(AccountsApiFactory factory) : IClassFixture<AccountsApiFactory>
{
    private readonly AccountsApiFactory _factory = factory;

    private HttpClient ClientFor(Guid userId, string? scope = null)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.SubHeader, userId.ToString());
        if (scope is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.ScopeHeader, scope);
        }

        return client;
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response) => await response.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string?> TitleAsync(HttpResponseMessage response) => (await Json(response)).GetProperty("title").GetString();

    private static (string? Code, string? Name) BankOf(JsonElement account) =>
        (account.GetProperty("bankCode").GetString(), account.GetProperty("bankName").GetString());

    [Fact]
    public async Task Banks_AreListed_WithCodeIspbAndNames_AndNeedAToken()
    {
        var banks = await ClientFor(Guid.NewGuid(), scope: "expenses.read").GetFromJsonAsync<JsonElement>("/banks");
        var anonymous = await _factory.CreateClient().GetAsync("/banks");

        var itau = banks.EnumerateArray().Single(b => b.GetProperty("code").GetString() == "341");
        Assert.True(banks.GetArrayLength() > 100);
        Assert.Equal(("60701190", "ITAÚ UNIBANCO S.A."), (itau.GetProperty("ispb").GetString(), itau.GetProperty("shortName").GetString()));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Account_CreatedWithABank_ShowsItsName_AndWithoutOne_HasNone()
    {
        var client = ClientFor(Guid.NewGuid());

        var withBank = await Json(await client.PostAsJsonAsync("/accounts", new { name = "Itau", scope = "Personal", bankCode = "341" }));
        var without = await Json(await client.PostAsJsonAsync("/accounts", new { name = "Carteira", scope = "Personal" }));
        var unknown = await client.PostAsJsonAsync("/accounts", new { name = "Errado", scope = "Personal", bankCode = "999" });

        Assert.Equal(("341", "ITAÚ UNIBANCO S.A."), BankOf(withBank));
        Assert.Equal(((string?)null, (string?)null), BankOf(without));
        Assert.Equal((HttpStatusCode.BadRequest, "account.bank_unknown"), (unknown.StatusCode, await TitleAsync(unknown)));
        Assert.Equal(2, (await client.GetFromJsonAsync<JsonElement>("/accounts")).GetArrayLength());
    }

    [Fact]
    public async Task Bank_IsSet_Changed_AndCleared()
    {
        var client = ClientFor(Guid.NewGuid());
        var id = (await Json(await client.PostAsJsonAsync("/accounts", new { name = "Conta", scope = "Personal" }))).GetProperty("id").GetString();

        var set = await client.PutAsJsonAsync($"/accounts/{id}/bank", new { bankCode = "260" });
        var changed = await client.PutAsJsonAsync($"/accounts/{id}/bank", new { bankCode = "77" });
        var invalid = await client.PutAsJsonAsync($"/accounts/{id}/bank", new { bankCode = "abc" });
        var listed = (await client.GetFromJsonAsync<JsonElement>("/accounts")).EnumerateArray().Single();
        var cleared = await client.DeleteAsync($"/accounts/{id}/bank");

        Assert.Equal((HttpStatusCode.OK, "260"), (set.StatusCode, BankOf(await Json(set)).Code));
        Assert.Equal(("077", "Banco Inter S.A."), BankOf(await Json(changed)));
        Assert.Equal((HttpStatusCode.BadRequest, "account.bank_invalid"), (invalid.StatusCode, await TitleAsync(invalid)));
        Assert.Equal("077", BankOf(listed).Code);
        Assert.Equal((HttpStatusCode.OK, (string?)null), (cleared.StatusCode, BankOf(await Json(cleared)).Code));
    }

    [Fact]
    public async Task Bank_OfSomeoneElsesAccount_IsNotFound_AndReadScopeIsForbidden()
    {
        var id = (await Json(await ClientFor(Guid.NewGuid()).PostAsJsonAsync("/accounts", new { name = "Conta", scope = "Personal" })))
            .GetProperty("id").GetString();

        var other = await ClientFor(Guid.NewGuid()).PutAsJsonAsync($"/accounts/{id}/bank", new { bankCode = "341" });
        var otherClear = await ClientFor(Guid.NewGuid()).DeleteAsync($"/accounts/{id}/bank");
        var readOnly = await ClientFor(Guid.NewGuid(), scope: "expenses.read").PutAsJsonAsync($"/accounts/{id}/bank", new { bankCode = "341" });

        Assert.Equal((HttpStatusCode.NotFound, "account.not_found"), (other.StatusCode, await TitleAsync(other)));
        Assert.Equal(HttpStatusCode.NotFound, otherClear.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, readOnly.StatusCode);
    }
}
