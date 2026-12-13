using System.Data;
using System.Data.Common;
using GiftCardSystem.Payments.Infrastructure.Persistence;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;

namespace GiftCardSystem.Api.Infrastructure.Transactions;

internal sealed class PurchaseTransaction(
    DbConnection connection, PurchasingDatabase purchasing, PaymentsDatabase payments)
{
    public async Task<T> RunAsync<T>(Func<Task<T>> operation, CancellationToken cancellationToken)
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
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            purchasing.ClearTracking();
            payments.ClearTracking();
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
}
