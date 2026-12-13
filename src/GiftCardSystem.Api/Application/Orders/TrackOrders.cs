using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Orders;

internal sealed class TrackOrders(IOrders orders, IPaymentAttempts attempts)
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
        return order is null ? null : new(order, await attempts.ListAsync([orderId], cancellationToken));
    }

    public async Task<PaymentAttemptInfo?> FindAttemptAsync(Guid userId, Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await attempts.FindAsync(attemptId, cancellationToken);
        return attempt is not null && await orders.FindAsync(userId, attempt.OrderId, cancellationToken) is not null
            ? attempt
            : null;
    }
}
