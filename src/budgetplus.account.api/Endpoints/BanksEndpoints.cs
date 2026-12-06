using Budgetplus.Accounts.Api.Setup;
using Budgetplus.Accounts.Application.Contracts;
using Budgetplus.Accounts.Domain.Banks;

namespace Budgetplus.Accounts.Api.Endpoints;

public static class BanksEndpoints
{
    public static IEndpointRouteBuilder MapBanksEndpoints(this IEndpointRouteBuilder app)
    {
        // ADR-0004: catalogo oficial de bancos (participantes do STR do Banco Central com codigo COMPE), so leitura.
        app.MapGet("/banks", () => Results.Ok(BankCatalog.All.Select(BankDto.From)))
            .WithTags("Banks")
            .RequireAuthorization(AuthenticationSetup.ReadPolicy);

        return app;
    }
}
