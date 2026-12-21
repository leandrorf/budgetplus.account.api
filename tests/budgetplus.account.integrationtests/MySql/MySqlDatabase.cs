using Budgetplus.Accounts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MySql;

namespace Budgetplus.Accounts.IntegrationTests.MySql;

/// <summary>
/// Um MySQL 8.4 do Testcontainers para o processo de teste inteiro (o Ryuk o remove no fim). Liga com
/// <c>BUDGETPLUS_MYSQL_TESTS=1</c>, porque precisa do Docker; o CI define a variavel.
/// </summary>
public static class MySqlServer
{
    public const string EnvironmentVariable = "BUDGETPLUS_MYSQL_TESTS";

    /// <summary>A mesma versao dos composes e do chart (ADR-0033).</summary>
    public const string Image = "mysql:8.4";

    private const string Password = "test";

    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static MySqlContainer? _container;

    public static bool Enabled => Environment.GetEnvironmentVariable(EnvironmentVariable) is "1" or "true";

    public static async Task<string> ConnectionStringForAsync(string database)
    {
        MySqlContainer container;
        await Gate.WaitAsync();
        try
        {
            container = _container ??= await StartAsync();
        }
        finally
        {
            Gate.Release();
        }

        // Sem SSL: o conector da Oracle tem corrida no handshake com conexoes em paralelo (o lrf.auth.api viu isso).
        return $"Server={container.Hostname};Port={container.GetMappedPublicPort(MySqlBuilder.MySqlPort)};" +
            $"Database={database};Uid=root;Pwd={Password};SslMode=Disabled;AllowPublicKeyRetrieval=true;";
    }

    private static async Task<MySqlContainer> StartAsync()
    {
        var container = new MySqlBuilder(Image).WithUsername("root").WithPassword(Password).Build();
        await container.StartAsync();
        return container;
    }
}

/// <summary>Um banco por classe de teste, criado pelas migrations (como o comando <c>migrate</c> faz) e apagado no fim.</summary>
public sealed class MySqlDatabase : IAsyncLifetime
{
    private readonly string _name = $"account_test_{Guid.NewGuid():N}";
    private string? _connectionString;

    public AccountsDbContext NewContext() => new(new DbContextOptionsBuilder<AccountsDbContext>()
        .UseMySQL(_connectionString
            ?? throw new InvalidOperationException($"Defina {MySqlServer.EnvironmentVariable}=1 para usar o MySQL."))
        .Options);

    public async Task InitializeAsync()
    {
        if (!MySqlServer.Enabled)
        {
            return;
        }

        _connectionString = await MySqlServer.ConnectionStringForAsync(_name);
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        if (_connectionString is null)
        {
            return;
        }

        await using var db = NewContext();
        await db.Database.EnsureDeletedAsync();
    }
}

/// <summary>As classes de MySQL rodam uma de cada vez: mesmo container e o conector da Oracle em paralelo.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class MySqlCollection
{
    public const string Name = "MySql";
}

/// <summary>Teste que so roda com <c>BUDGETPLUS_MYSQL_TESTS=1</c>; sem a variavel, aparece como pulado.</summary>
public sealed class MySqlFactAttribute : FactAttribute
{
    public MySqlFactAttribute()
    {
        if (!MySqlServer.Enabled)
        {
            Skip = $"Defina {MySqlServer.EnvironmentVariable}=1 (com Docker) para rodar contra MySQL 8.4.";
        }
    }
}
