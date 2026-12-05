using Budgetplus.Accounts.Application.Abstractions;
using Budgetplus.Accounts.Domain.Common;
using Budgetplus.Accounts.Domain.Profiles;

namespace Budgetplus.Accounts.Application.Profiles;

/// <summary>PRF-1: perfil da pessoa. <c>UpdatedAtUtc</c> nulo = ainda nao foi salvo (valores padrao).</summary>
public sealed record UserProfileDto(string? FullName, string? Cpf, string DefaultCurrency, DateTimeOffset? UpdatedAtUtc)
{
    public static readonly UserProfileDto Empty = new(null, null, UserProfile.DefaultCurrencyCode, null);

    public static UserProfileDto From(UserProfile p) => new(p.FullName, p.Cpf, p.DefaultCurrency, p.UpdatedAtUtc);
}

/// <summary><c>GET /profile/me</c>: sem perfil salvo, devolve os valores padrao (nunca 404).</summary>
public sealed class GetProfileHandler(IUserProfileRepository profiles)
{
    public async Task<UserProfileDto> HandleAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
        await profiles.GetAsync(ownerUserId, cancellationToken) is { } profile ? UserProfileDto.From(profile) : UserProfileDto.Empty;
}

public sealed record SaveProfileCommand(Guid OwnerUserId, string? FullName, string? Cpf, string? DefaultCurrency);

/// <summary><c>PUT /profile/me</c>: cria no primeiro salvamento, depois substitui os tres campos.</summary>
public sealed class SaveProfileHandler(IUserProfileRepository profiles, IUnitOfWork unitOfWork, TimeProvider timeProvider)
{
    public async Task<Result<UserProfileDto>> HandleAsync(SaveProfileCommand command, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var profile = await profiles.GetAsync(command.OwnerUserId, cancellationToken);
        if (profile is null)
        {
            var created = UserProfile.Create(command.OwnerUserId, command.FullName, command.Cpf, command.DefaultCurrency, now);
            if (created.IsFailure)
            {
                return Result.Failure<UserProfileDto>(created.Error);
            }

            profile = created.Value;
            await profiles.AddAsync(profile, cancellationToken);
        }
        else
        {
            var update = profile.Update(command.FullName, command.Cpf, command.DefaultCurrency, now);
            if (update.IsFailure)
            {
                return Result.Failure<UserProfileDto>(update.Error);
            }

            profiles.Update(profile);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return UserProfileDto.From(profile);
    }
}
