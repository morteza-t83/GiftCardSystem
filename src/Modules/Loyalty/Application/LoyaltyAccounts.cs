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

    public async Task<bool> TryReserveAsync(ReservePointsCommand command, CancellationToken cancellationToken)
    {
        var account = await LockAccountAsync(command.UserId, cancellationToken);
        if (!account.TryReserve(command.Points))
        {
            return false;
        }

        await database.Accounts.Where(row => row.UserId == account.UserId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReservedPoints,
                account.ReservedPoints), cancellationToken);
        database.PointReservations.Add(new(command.PaymentAttemptId, account.UserId, command.Points,
            PointReservationStatus.Reserved));
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SettleReservationAsync(SettlePointReservationCommand command, CancellationToken cancellationToken)
    {
        var account = await LockAccountAsync(command.UserId, cancellationToken);
        var reservations = database.PointReservations.Where(row =>
            row.PaymentAttemptId == command.PaymentAttemptId && row.UserId == account.UserId);
        var reservation = await reservations.AsNoTracking().SingleAsync(cancellationToken);
        var status = account.Settle(reservation.Points, reservation.Status, command.Succeeded);
        if (status == reservation.Status)
        {
            return;
        }

        await reservations.ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status), cancellationToken);
        await database.Accounts.Where(row => row.UserId == account.UserId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.ReservedPoints, account.ReservedPoints)
                .SetProperty(row => row.Balance, account.Balance), cancellationToken);
    }

    public int CalculatePurchasePoints(long paidAmount) => LoyaltyPoint.ForPurchase(paidAmount);

    public async Task AwardPurchasePointsAsync(Guid userId, long paidAmount, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Awarding purchase points requires a receipt confirmation transaction.");
        }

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

    private async Task<LoyaltyAccount> LockAccountAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Changing a point reservation requires a purchase transaction.");
        }

        var matches = await database.Accounts.FromSql($"""
            SELECT * FROM loyalty."Accounts" WHERE "UserId" = {userId} FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        var row = matches.Single();
        return new(row.UserId, row.Balance, row.ReservedPoints);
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
