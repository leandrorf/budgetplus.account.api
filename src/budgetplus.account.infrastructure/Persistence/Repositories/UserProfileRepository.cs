using Budgetplus.Accounts.Application.Abstractions;
using Budgetplus.Accounts.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace Budgetplus.Accounts.Infrastructure.Persistence.Repositories;

internal sealed class UserProfileRepository(AccountsDbContext dbContext) : IUserProfileRepository
{
    public Task<UserProfile?> GetAsync(Guid ownerUserId, CancellationToken cancellationToken) =>
        dbContext.UserProfiles.FirstOrDefaultAsync(p => p.OwnerUserId == ownerUserId, cancellationToken);

    public async Task AddAsync(UserProfile profile, CancellationToken cancellationToken) =>
        await dbContext.UserProfiles.AddAsync(profile, cancellationToken);

    public void Update(UserProfile profile) => dbContext.UserProfiles.Update(profile);
}
