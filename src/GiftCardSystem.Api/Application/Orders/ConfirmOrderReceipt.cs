using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Orders;

internal sealed class ConfirmOrderReceipt(
    IOrders orders, IGiftCardIssuances issuances, ILoyaltyAccounts loyalty, ReceiptConfirmationTransaction transaction)
{
    public Task<OrderReceiptResult?> ExecuteAsync(Guid userId, Guid orderId, CancellationToken cancellationToken) =>
        transaction.RunAsync<OrderReceiptResult?>(async () =>
        {
            var order = await orders.LockOwnedAsync(userId, orderId, cancellationToken);
            if (order is null)
            {
                return null;
            }

            if (order.Status is not (OrderStatus.AwaitingReceiptConfirmation or OrderStatus.Completed))
            {
                return new(order.Status, Receipt: null);
            }

            var points = loyalty.CalculatePurchasePoints(order.PayableAmount);
            var confirmation = await issuances.ConfirmReceiptAsync(orderId, points, cancellationToken);
            if (!confirmation.Created)
            {
                return new(order.Status, confirmation.Receipt);
            }

            await loyalty.AwardPurchasePointsAsync(userId, order.PayableAmount, cancellationToken);
            var status = await orders.CompleteAsync(order, cancellationToken);
            return new(status, confirmation.Receipt);
        }, cancellationToken);
}
