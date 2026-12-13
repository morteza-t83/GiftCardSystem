using System.Data;
using System.Data.Common;
using GiftCardSystem.GiftCards.Infrastructure.Persistence;
using GiftCardSystem.Loyalty.Infrastructure.Persistence;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;

namespace GiftCardSystem.Api.Infrastructure.Transactions;

internal sealed class ReceiptConfirmationTransaction(
    DbConnection connection, PurchasingDatabase purchasing, GiftCardsDatabase giftCards, LoyaltyDatabase loyalty)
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
            await using var giftCardsEnlistment = await giftCards.EnlistAsync(transaction, cancellationToken);
            await using var loyaltyEnlistment = await loyalty.EnlistAsync(transaction, cancellationToken);
            var result = await operation();
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            purchasing.ClearTracking();
            giftCards.ClearTracking();
            loyalty.ClearTracking();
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
