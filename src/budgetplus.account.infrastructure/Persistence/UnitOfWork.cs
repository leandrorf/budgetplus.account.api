using Budgetplus.Accounts.Application.Abstractions;

namespace Budgetplus.Accounts.Infrastructure.Persistence;

internal sealed class UnitOfWork(AccountsDbContext dbContext) : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
