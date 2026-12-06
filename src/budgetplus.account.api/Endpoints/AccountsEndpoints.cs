using Budgetplus.Accounts.Api.Setup;
using Budgetplus.Accounts.Application.Accounts;
using Budgetplus.Accounts.Domain.Accounts;
using Budgetplus.Accounts.Domain.Common;

namespace Budgetplus.Accounts.Api.Endpoints;

/// <param name="BankCode">ADR-0004: codigo COMPE do banco (opcional), do catalogo em <c>GET /banks</c>.</param>
public sealed record CreateAccountRequest(string Name, string Scope, string? TaxId, string? Currency, string? BankCode = null);

/// <summary>ADR-0004: o banco da conta, pelo codigo COMPE.</summary>
public sealed record AccountBankRequest(string? BankCode);

public sealed record RenameAccountRequest(string Name);

/// <summary>INV-13: saldo no fim do dia <c>Date</c> (<c>yyyy-MM-dd</c>).</summary>
public sealed record OpeningBalanceRequest(decimal? Amount, DateOnly? Date);

public static class AccountsEndpoints
{
    public static IEndpointRouteBuilder MapAccountsEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/accounts").WithTags("Accounts");

        group.MapGet("/", async (HttpContext http, ListAccountsHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            return Results.Ok(await handler.HandleAsync(owner.Value, ct));
        }).RequireAuthorization(AuthenticationSetup.ReadPolicy);

        group.MapGet("/{id:guid}", async (Guid id, HttpContext http, GetAccountHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(id, owner.Value, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.ReadPolicy);

        group.MapPost("/", async (CreateAccountRequest request, HttpContext http, CreateAccountHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            if (!Enum.TryParse<AccountScope>(request.Scope, ignoreCase: true, out var scope))
            {
                return HttpResults.Problem(Error.Validation("account.scope_invalid", "Escopo invalido: use 'Personal' ou 'Business'."));
            }

            var result = await handler.HandleAsync(
                new CreateAccountCommand(owner.Value, request.Name, scope, request.TaxId, request.Currency, request.BankCode), ct);

            return result.IsSuccess
                ? Results.Created($"/accounts/{result.Value.Id}", result.Value)
                : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        group.MapPut("/{id:guid}", async (Guid id, RenameAccountRequest request, HttpContext http, RenameAccountHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(new RenameAccountCommand(id, owner.Value, request.Name), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        // INV-13: saldo da conta no fim de um dia, para o saldo projetado da previsao.
        group.MapPut("/{id:guid}/opening-balance", async (
            Guid id, OpeningBalanceRequest request, HttpContext http, SetOpeningBalanceHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            if (request.Amount is not { } amount || request.Date is not { } date)
            {
                return HttpResults.Problem(Error.Validation(
                    "account.opening_balance_required", "Informe o saldo e a data a que ele se refere."));
            }

            var result = await handler.HandleAsync(new SetOpeningBalanceCommand(id, owner.Value, amount, date), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        group.MapDelete("/{id:guid}/opening-balance", async (
            Guid id, HttpContext http, ClearOpeningBalanceHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(id, owner.Value, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        // ADR-0004: o banco da conta (codigo do catalogo); DELETE tira.
        group.MapPut("/{id:guid}/bank", async (
            Guid id, AccountBankRequest request, HttpContext http, SetAccountBankHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(new SetAccountBankCommand(id, owner.Value, request.BankCode), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        group.MapDelete("/{id:guid}/bank", async (
            Guid id, HttpContext http, ClearAccountBankHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(id, owner.Value, ct);
            return result.IsSuccess ? Results.Ok(result.Value) : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        group.MapDelete("/{id:guid}", async (Guid id, HttpContext http, DeactivateAccountHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(id, owner.Value, ct);
            return result.IsSuccess ? Results.NoContent() : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        return app;
    }
}
