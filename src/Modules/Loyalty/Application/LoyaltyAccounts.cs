using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Loyalty.Domain;
using GiftCardSystem.Loyalty.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Loyalty.Application;

internal sealed class LoyaltyAccounts(LoyaltyDbContext database) : ILoyaltyAccounts
{
    public long ConvertPointsToDiscount(int points) => LoyaltyPoint.ToDiscount(points);

    public async Task<bool> HasAvailablePointsAsync(Guid userId, int points, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        var account = await FindAsync(userId, cancellationToken);
        return points <= (account?.AvailablePoints ?? 0);
    }

    public async Task CreateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var account = new LoyaltyAccount(userId);
        database.Accounts.Add(new(account.UserId, account.Balance, account.ReservedPoints));
        await database.SaveChangesAsync(cancellationToken);
    }

    public async Task<LoyaltyAccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken)
    {
        var row = await database.Accounts.AsNoTracking()
            .SingleOrDefaultAsync(account => account.UserId == userId, cancellationToken);
        if (row is null)
        {
            return null;
        }

        var account = new LoyaltyAccount(row.UserId, row.Balance, row.ReservedPoints);
        return new(account.Balance, account.ReservedPoints, account.AvailablePoints);
    }
}
