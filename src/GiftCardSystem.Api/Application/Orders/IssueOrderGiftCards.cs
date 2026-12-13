using GiftCardSystem.Api.Application.Notifications;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Orders;

internal sealed class IssueOrderGiftCards(
    IOrders orders, IGiftCardIssuances issuances, IssuanceTransaction transaction, NotifyOrderReady notify)
{
    public async Task<OrderIssuanceResult?> ExecuteAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        var result = await transaction.RunAsync<OrderIssuanceResult?>(async () =>
        {
            var order = await orders.LockOwnedAsync(userId, orderId, cancellationToken);
            if (order is null)
            {
                return null;
            }

            if (order.Status != OrderStatus.Paid)
            {
                return new(order.Status, await issuances.FindAsync(orderId, cancellationToken));
            }

            var items = order.Items.Select(item => new PurchasedCardItem(item.Amount, item.Quantity)).ToArray();
            var issuance = await issuances.IssueAsync(orderId, items, cancellationToken);
            var status = issuance.Created ? await orders.RecordIssuanceAsync(order, cancellationToken) : order.Status;
            return new(status, issuance.Issuance, issuance.Created);
        }, cancellationToken);

        if (result?.Created == true)
        {
            await notify.ExecuteAsync(new(userId, orderId));
        }

        return result;
    }
}
