using System.Data;
using System.Data.Common;
using GiftCardSystem.Loyalty.Infrastructure.Persistence;
using GiftCardSystem.Payments.Infrastructure.Persistence;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;

namespace GiftCardSystem.Api.Infrastructure.Transactions;

internal sealed class PurchaseTransaction(
    DbConnection connection, PurchasingDatabase purchasing, PaymentsDatabase payments, LoyaltyDatabase loyalty)
{
    public async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken,
        Func<T, bool>? shouldCommit = null)
    {
        var openedConnection = connection.State != ConnectionState.Open;
        if (openedConnection)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
            await using var purchasingEnlistment = await purchasing.EnlistAsync(transaction, cancellationToken);
            await using var paymentsEnlistment = await payments.EnlistAsync(transaction, cancellationToken);
            await using var loyaltyEnlistment = await loyalty.EnlistAsync(transaction, cancellationToken);
            var result = await operation();
            if (shouldCommit is not null && !shouldCommit(result))
            {
                await transaction.RollbackAsync(cancellationToken);
                ClearTracking();
                return result;
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            ClearTracking();
            throw;
        }
        finally
        {
            if (openedConnection)
            {
                await connection.CloseAsync();
            }
        }
    }

    private void ClearTracking()
    {
        purchasing.ClearTracking();
        payments.ClearTracking();
        loyalty.ClearTracking();
    }
}
