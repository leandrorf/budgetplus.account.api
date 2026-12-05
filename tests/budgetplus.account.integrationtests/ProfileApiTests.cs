using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Budgetplus.Accounts.IntegrationTests;

/// <summary>PRF-1: <c>GET/PUT /profile/me</c>, sempre o perfil de quem chama.</summary>
public sealed class ProfileApiTests(AccountsApiFactory factory) : IClassFixture<AccountsApiFactory>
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

    [Fact]
    public async Task Get_WithoutToken_ReturnsUnauthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/profile/me")).StatusCode);

    [Fact]
    public async Task Get_BeforeSaving_ReturnsDefaults()
    {
        var profile = await ClientFor(Guid.NewGuid()).GetFromJsonAsync<JsonElement>("/profile/me");

        Assert.Equal(JsonValueKind.Null, profile.GetProperty("fullName").ValueKind);
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("cpf").ValueKind);
        Assert.Equal("BRL", profile.GetProperty("defaultCurrency").GetString());
        Assert.Equal(JsonValueKind.Null, profile.GetProperty("updatedAtUtc").ValueKind);
    }

    [Fact]
    public async Task Put_ThenGet_ReturnsTheSavedProfile()
    {
        var client = ClientFor(Guid.NewGuid());

        var put = await client.PutAsJsonAsync("/profile/me", new { fullName = " Maria da Silva ", cpf = "529.982.247-25", defaultCurrency = "usd" });

        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        var saved = await put.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Maria da Silva", saved.GetProperty("fullName").GetString());
        Assert.Equal("52998224725", saved.GetProperty("cpf").GetString());
        Assert.Equal("USD", saved.GetProperty("defaultCurrency").GetString());
        Assert.NotEqual(JsonValueKind.Null, saved.GetProperty("updatedAtUtc").ValueKind);

        var get = await client.GetFromJsonAsync<JsonElement>("/profile/me");
        Assert.Equal(saved.ToString(), get.ToString());
    }

    [Fact]
    public async Task Put_Again_ReplacesTheFields()
    {
        var client = ClientFor(Guid.NewGuid());
        await client.PutAsJsonAsync("/profile/me", new { fullName = "Maria", cpf = "52998224725", defaultCurrency = "USD" });

        var put = await client.PutAsJsonAsync("/profile/me", new { fullName = "Maria Souza" });

        var saved = await put.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Maria Souza", saved.GetProperty("fullName").GetString());
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("cpf").ValueKind);
        Assert.Equal("BRL", saved.GetProperty("defaultCurrency").GetString());
    }

    [Theory]
    [InlineData("profile.cpf_invalid", "Maria", "529.982.247-24", "BRL")]
    [InlineData("profile.currency_invalid", "Maria", null, "REAL")]
    public async Task Put_Invalid_Returns400_AndKeepsTheProfile(string code, string fullName, string? cpf, string currency)
    {
        var client = ClientFor(Guid.NewGuid());
        await client.PutAsJsonAsync("/profile/me", new { fullName = "Antes", cpf = "52998224725" });

        var put = await client.PutAsJsonAsync("/profile/me", new { fullName, cpf, defaultCurrency = currency });

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Equal(code, (await put.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
        var kept = await client.GetFromJsonAsync<JsonElement>("/profile/me");
        Assert.Equal("Antes", kept.GetProperty("fullName").GetString());
        Assert.Equal("52998224725", kept.GetProperty("cpf").GetString());
    }

    [Fact]
    public async Task Put_NameTooLong_Returns400()
    {
        var put = await ClientFor(Guid.NewGuid()).PutAsJsonAsync("/profile/me", new { fullName = new string('a', 201) });

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Equal("profile.full_name_too_long", (await put.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Profiles_AreIsolatedPerOwner()
    {
        var userA = ClientFor(Guid.NewGuid());
        await userA.PutAsJsonAsync("/profile/me", new { fullName = "Pessoa A", cpf = "52998224725" });

        var other = await ClientFor(Guid.NewGuid()).GetFromJsonAsync<JsonElement>("/profile/me");

        Assert.Equal(JsonValueKind.Null, other.GetProperty("fullName").ValueKind);
        Assert.Equal(JsonValueKind.Null, other.GetProperty("cpf").ValueKind);
    }

    [Fact]
    public async Task Put_NeedsTheWriteScope()
    {
        var client = ClientFor(Guid.NewGuid(), scope: "expenses.read");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/profile/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync("/profile/me", new { fullName = "X" })).StatusCode);
    }
}
