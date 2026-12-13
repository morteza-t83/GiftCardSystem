using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GiftCardSystem.Loyalty.Infrastructure.Persistence;

public sealed class LoyaltyDatabase
{
    private readonly LoyaltyDbContext database;

    internal LoyaltyDatabase(LoyaltyDbContext database) => this.database = database;

    public Task MigrateAsync(CancellationToken cancellationToken) =>
        database.Database.MigrateAsync(cancellationToken);

    public async Task<IDbContextTransaction> EnlistAsync(
        DbTransaction transaction, CancellationToken cancellationToken)
    {
        var enlistment = await database.Database.UseTransactionAsync(transaction, cancellationToken);
        return enlistment!;
    }

    public void ClearTracking() => database.ChangeTracker.Clear();
}
