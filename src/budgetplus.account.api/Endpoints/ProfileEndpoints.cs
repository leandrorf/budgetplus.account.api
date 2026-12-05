using Budgetplus.Accounts.Api.Setup;
using Budgetplus.Accounts.Application.Profiles;

namespace Budgetplus.Accounts.Api.Endpoints;

/// <summary>PRF-1: corpo do <c>PUT /profile/me</c>. Campo ausente ou vazio limpa; moeda vazia volta a BRL.</summary>
public sealed record SaveProfileRequest(string? FullName, string? Cpf, string? DefaultCurrency);

/// <summary>PRF-1: o perfil de quem chama; nao ha como ler ou gravar o de outra pessoa.</summary>
public static class ProfileEndpoints
{
    public static IEndpointRouteBuilder MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/profile").WithTags("Profile");

        group.MapGet("/me", async (HttpContext http, GetProfileHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            return owner is null ? Results.Unauthorized() : Results.Ok(await handler.HandleAsync(owner.Value, ct));
        }).RequireAuthorization(AuthenticationSetup.ReadPolicy);

        group.MapPut("/me", async (SaveProfileRequest request, HttpContext http, SaveProfileHandler handler, CancellationToken ct) =>
        {
            var owner = http.User.GetUserId();
            if (owner is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(
                new SaveProfileCommand(owner.Value, request.FullName, request.Cpf, request.DefaultCurrency), ct);
            return result.IsSuccess ? Results.Ok(result.Value) : HttpResults.Problem(result.Error);
        }).RequireAuthorization(AuthenticationSetup.WritePolicy);

        return app;
    }
}
