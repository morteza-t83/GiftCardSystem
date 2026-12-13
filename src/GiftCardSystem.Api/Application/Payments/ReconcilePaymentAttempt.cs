using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed class ReconcilePaymentAttempt(
    TrackOrders tracking, RecoverPaymentStart paymentStart, PurchaseTransaction transaction, IOrders orders, IPaymentAttempts attempts)
{
    public async Task<ReconciledPaymentAttempt?> ExecuteAsync(Guid userId, Guid attemptId, CancellationToken cancellationToken)
    {
        if (await tracking.FindAttemptWithOrderAsync(userId, attemptId, cancellationToken) is not { } purchase)
        {
            return null;
        }

        var (order, attempt) = purchase;
        if (attempt.Status != PaymentStatus.Pending)
        {
            return new(attempt, order.Status);
        }

        var outcome = await paymentStart.TryStartOrReadAsync(attempt, cancellationToken);
        if (outcome is null)
        {
            return new(attempt, order.Status);
        }

        if (outcome.PaymentAttemptId != attempt.PaymentAttemptId || outcome.Amount != attempt.Amount)
        {
            throw new InvalidOperationException("The simulator outcome does not match the persisted payment attempt.");
        }

        if (outcome.Status is not (PaymentStatus.Succeeded or PaymentStatus.Failed))
        {
            return new(attempt, order.Status);
        }

        return await transaction.RunAsync(async () =>
        {
            var lockedOrder = await orders.LockForPaymentAsync(userId, order, cancellationToken);
            var (recorded, applied) = await attempts.ApplyOutcomeAsync(attempt, outcome.Status, cancellationToken);
            var orderStatus = applied
                ? await orders.ApplyPaymentOutcomeAsync(lockedOrder, recorded.Status == PaymentStatus.Succeeded, cancellationToken)
                : lockedOrder.Status;
            return new ReconciledPaymentAttempt(recorded, orderStatus);
        }, cancellationToken);
    }
}
