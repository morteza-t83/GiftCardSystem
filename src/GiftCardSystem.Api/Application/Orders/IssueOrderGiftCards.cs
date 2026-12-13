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
            var order = await orders.LockForIssuanceAsync(userId, orderId, cancellationToken);
            if (order is null)
            {
                return null;
            }

            var existing = await issuances.FindAsync(orderId, cancellationToken);
            if (existing is not null || order.Status != OrderStatus.Paid)
            {
                return new(order.Status, existing);
            }

            var items = order.Items.Select(item => new PurchasedCardItem(item.Amount, item.Quantity)).ToArray();
            var issuance = await issuances.IssueAsync(orderId, items, cancellationToken);
            var status = await orders.RecordIssuanceAsync(order, cancellationToken);
            return new(status, issuance, Created: true);
        }, cancellationToken);

        if (result?.Created == true)
        {
            await notify.ExecuteAsync(new(userId, orderId));
        }

        return result;
    }
}
