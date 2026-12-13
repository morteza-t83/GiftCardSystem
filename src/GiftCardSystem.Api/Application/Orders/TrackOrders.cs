using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Orders;

internal sealed class TrackOrders(IOrders orders, IPaymentAttempts attempts, IGiftCardIssuances issuances)
{
    public async Task<IReadOnlyList<TrackedOrder>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var purchases = await orders.ListAsync(userId, cancellationToken);
        var paymentAttempts = await attempts.ListAsync(purchases.Select(order => order.OrderId).ToArray(), cancellationToken);
        var byOrder = paymentAttempts.ToLookup(attempt => attempt.OrderId);
        return purchases.Select(order => new TrackedOrder(order, byOrder[order.OrderId].ToArray())).ToArray();
    }

    public async Task<TrackedOrder?> FindAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await orders.FindAsync(userId, orderId, cancellationToken);
        if (order is null)
        {
            return null;
        }

        var issuance = order.Status is OrderStatus.AwaitingReceiptConfirmation or OrderStatus.Completed
            ? await issuances.FindAsync(orderId, cancellationToken)
            : null;
        if (issuance?.ReceiptConfirmation is not null && order.Status == OrderStatus.AwaitingReceiptConfirmation)
        {
            // The receipt transaction committed between the order and issuance reads.
            order = order with { Status = OrderStatus.Completed };
        }

        return new(order, await attempts.ListAsync([orderId], cancellationToken), issuance);
    }

    public async Task<PaymentAttemptInfo?> FindAttemptAsync(Guid userId, Guid attemptId, CancellationToken cancellationToken) =>
        (await FindAttemptWithOrderAsync(userId, attemptId, cancellationToken))?.Attempt;

    public async Task<(OrderInfo Order, PaymentAttemptInfo Attempt)?> FindAttemptWithOrderAsync(
        Guid userId, Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await attempts.FindAsync(attemptId, cancellationToken);
        if (attempt is null || await orders.FindAsync(userId, attempt.OrderId, cancellationToken) is not { } order)
        {
            return null;
        }

        if (attempt.Status == PaymentStatus.Pending && order.Status != OrderStatus.AwaitingPayment)
        {
            // Reconciliation can commit between the attempt and order reads.
            attempt = await attempts.FindAsync(attemptId, cancellationToken)
                ?? throw new InvalidOperationException("The payment attempt was lost while reading the order.");
        }

        return (order, attempt);
    }
}
