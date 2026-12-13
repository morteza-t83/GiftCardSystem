using System.Data;
using System.Data.Common;
using GiftCardSystem.Identity.Infrastructure;
using GiftCardSystem.Loyalty.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;

namespace GiftCardSystem.Api.Infrastructure.Transactions;

internal sealed class RegistrationTransaction(DbConnection connection, IServiceProvider modules)
{
    private DbTransaction? active;
    private IDbContextTransaction? identity;
    private IDbContextTransaction? loyalty;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        active = await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            identity = await modules.EnlistIdentityAsync(active, cancellationToken);
            loyalty = await modules.EnlistLoyaltyAsync(active, cancellationToken);
        }
        catch
        {
            await RollbackAsync();
            throw;
        }
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        await active!.CommitAsync(cancellationToken);
        await ReleaseAsync();
    }

    public async Task RollbackAsync()
    {
        if (active is null)
        {
            return;
        }

        try
        {
            await active.RollbackAsync(CancellationToken.None);
        }
        finally
        {
            await ReleaseAsync();
            modules.ClearIdentityTracking();
            modules.ClearLoyaltyTracking();
        }
    }

    private async Task ReleaseAsync()
    {
        var transaction = active!;
        active = null;
        await using var sharedTransaction = transaction;
        await using var identityEnlistment = identity;
        await using var loyaltyEnlistment = loyalty;
        identity = null;
        loyalty = null;
    }
}
