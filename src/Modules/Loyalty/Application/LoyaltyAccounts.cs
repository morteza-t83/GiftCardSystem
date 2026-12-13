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
        var reservation = account.TryReserve(command.PaymentAttemptId, command.Points);
        if (reservation is null)
        {
            return false;
        }

        await database.Accounts.Where(row => row.UserId == account.UserId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.ReservedPoints,
                account.ReservedPoints), cancellationToken);
        database.PointReservations.Add(new(reservation.PaymentAttemptId, account.UserId, reservation.Points,
            reservation.Status));
        await database.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task SettleReservationAsync(SettlePointReservationCommand command, CancellationToken cancellationToken)
    {
        var account = await LockAccountAsync(command.UserId, cancellationToken);
        var reservations = database.PointReservations.Where(row =>
            row.PaymentAttemptId == command.PaymentAttemptId && row.UserId == account.UserId);
        var persisted = await reservations.AsNoTracking().SingleAsync(cancellationToken);
        var reservation = account.Settle(new(persisted.PaymentAttemptId, persisted.Points, persisted.Status), command.Succeeded);
        if (reservation.Status == persisted.Status)
        {
            return;
        }

        await reservations.ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, reservation.Status),
            cancellationToken);
        await database.Accounts.Where(row => row.UserId == account.UserId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(row => row.ReservedPoints, account.ReservedPoints)
                .SetProperty(row => row.Balance, account.Balance), cancellationToken);
    }

    public int CalculatePurchasePoints(long paidAmount) => LoyaltyPoint.ForPurchase(paidAmount);

    public async Task AwardPurchasePointsAsync(Guid userId, long paidAmount, CancellationToken cancellationToken)
    {
        var account = await LockAccountAsync(userId, cancellationToken);
        account.AwardPurchasePoints(paidAmount);
        await database.Accounts.Where(row => row.UserId == account.UserId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Balance, account.Balance), cancellationToken);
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
            throw new InvalidOperationException("Changing a Loyalty Account requires a transaction.");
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
