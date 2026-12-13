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

    public int CalculatePurchasePoints(long paidAmount) => LoyaltyPoint.ForPurchase(paidAmount);

    public async Task AwardPurchasePointsAsync(Guid userId, long paidAmount, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Awarding purchase points requires a receipt confirmation transaction.");
        }

        // PostgreSQL takes the account row lock and applies the increment to the current balance.
        var points = CalculatePurchasePoints(paidAmount);
        var updated = await database.Accounts.Where(account => account.UserId == userId)
            .ExecuteUpdateAsync(update => update.SetProperty(account => account.Balance,
                account => account.Balance + points), cancellationToken);
        if (updated != 1)
        {
            throw new InvalidOperationException("The buyer has no Loyalty Account.");
        }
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
