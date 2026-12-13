using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

public sealed class PurchasingDatabase
{
    private readonly PurchasingDbContext database;

    internal PurchasingDatabase(PurchasingDbContext database) => this.database = database;

    public Task MigrateAsync(CancellationToken cancellationToken) =>
        database.Database.MigrateAsync(cancellationToken);
}
