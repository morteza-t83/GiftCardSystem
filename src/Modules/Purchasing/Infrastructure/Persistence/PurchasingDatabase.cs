using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

public sealed class PurchasingDatabase
{
    private readonly PurchasingDbContext database;

    internal PurchasingDatabase(PurchasingDbContext database) => this.database = database;

    public Task<IDbContextTransaction?> EnlistAsync(DbTransaction transaction, CancellationToken cancellationToken) =>
        database.Database.UseTransactionAsync(transaction, cancellationToken);

    public void ClearTracking() => database.ChangeTracker.Clear();

    public Task MigrateAsync(CancellationToken cancellationToken) =>
        database.Database.MigrateAsync(cancellationToken);
}
