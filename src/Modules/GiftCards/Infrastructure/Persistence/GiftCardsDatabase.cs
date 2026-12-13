using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace GiftCardSystem.GiftCards.Infrastructure.Persistence;

public sealed class GiftCardsDatabase
{
    private readonly GiftCardsDbContext database;

    internal GiftCardsDatabase(GiftCardsDbContext database) => this.database = database;

    public Task<IDbContextTransaction?> EnlistAsync(DbTransaction transaction, CancellationToken cancellationToken) =>
        database.Database.UseTransactionAsync(transaction, cancellationToken);

    public void ClearTracking() => database.ChangeTracker.Clear();

    public Task MigrateAsync(CancellationToken cancellationToken) =>
        database.Database.MigrateAsync(cancellationToken);
}
