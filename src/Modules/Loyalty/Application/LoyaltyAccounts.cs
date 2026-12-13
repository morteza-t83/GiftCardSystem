using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Loyalty.Domain;
using GiftCardSystem.Loyalty.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Loyalty.Application;

internal sealed class LoyaltyAccounts(LoyaltyDbContext database) : ILoyaltyAccounts
{
    public async Task CreateAsync(Guid userId, CancellationToken cancellationToken)
    {
        database.Accounts.Add(new LoyaltyAccount(userId));
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<LoyaltyAccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = await database.Accounts.AsNoTracking()
            .SingleOrDefaultAsync(account => account.UserId == userId, cancellationToken);
        return account is null ? null : new(account.Balance, account.ReservedPoints, account.AvailablePoints);
    }
}
