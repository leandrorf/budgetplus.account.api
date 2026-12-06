using Budgetplus.Accounts.Api.Endpoints;
using Budgetplus.Accounts.Api.Setup;
using Budgetplus.Accounts.Infrastructure;
using Budgetplus.Accounts.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

// BETA-6 (ADR-0031): "erase <id>" apaga os dados de uma pessoa e termina, sem subir o servidor.
var eraseOwnerId = EraseCommand.Parse(ref args);
// ADR-0003: "migrate" e "wait-migrations" cuidam do banco e terminam, tambem sem subir o servidor.
var migrateMode = MigrateCommand.Parse(ref args);

var builder = WebApplication.CreateBuilder(args);
builder.AddStructuredLogging();
builder.AddTelemetry();
builder.AddStandardHealthChecks()
    .AddDbContextCheck<AccountsDbContext>("database", tags: [ObservabilitySetup.ReadyTag]);

const string SpaCorsPolicy = "spa";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173"];

builder.Services.AddAccountsInfrastructure(builder.Configuration);
builder.Services.AddAccountsAuthentication(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddCors(options =>
{
    options.AddPolicy(SpaCorsPolicy, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod());
});

var app = builder.Build();

switch (migrateMode)
{
    case MigrateCommand.Mode.Apply:
        await InitializeDatabaseAsync(app);
        app.Logger.LogInformation("Migrations aplicadas.");
        return 0;
    case MigrateCommand.Mode.Wait:
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();
            return await MigrateCommand.WaitAsync(db, app.Logger, TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(3));
        }
}

if (eraseOwnerId is not null)
{
    await InitializeDatabaseAsync(app);
    return await EraseCommand.RunAsync(app.Services, eraseOwnerId, Console.Out);
}

app.UseCorrelationId();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors(SpaCorsPolicy);
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapAccountsEndpoints();
app.MapCreditCardsEndpoints();
app.MapPaymentMethodsEndpoints();
app.MapBanksEndpoints();
app.MapInternalEndpoints();
app.MapUserDataEndpoints();
app.MapProfileEndpoints();

// Com a migration num Job (Database:MigrateOnStartup=false), a subida nao mexe no esquema.
if (app.Configuration.GetValue(MigrateCommand.OnStartupKey, true))
{
    await InitializeDatabaseAsync(app);
}

app.Run();
return 0;

static async Task InitializeDatabaseAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AccountsDbContext>();

    if (db.Database.IsRelational())
    {
        await ApplyMigrationsWithRetryAsync(db, app.Logger);
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }
}

static async Task ApplyMigrationsWithRetryAsync(AccountsDbContext db, ILogger logger)
{
    const int maxAttempts = 10;
    for (var attempt = 1; attempt <= maxAttempts; attempt++)
    {
        try
        {
            await db.Database.MigrateAsync();
            return;
        }
        catch (Exception ex) when (attempt < maxAttempts)
        {
            logger.LogWarning(ex, "Banco indisponivel (tentativa {Attempt}/{Max}). Retentando...", attempt, maxAttempts);
            await Task.Delay(TimeSpan.FromSeconds(3));
        }
    }
}

// Necessario para WebApplicationFactory nos testes de integracao.
public partial class Program;
