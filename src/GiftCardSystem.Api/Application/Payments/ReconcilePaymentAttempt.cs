using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed class ReconcilePaymentAttempt(
    TrackOrders tracking, RecoverPaymentStart paymentStart, PurchaseTransaction transaction, IOrders orders,
    IPaymentAttempts attempts, ILoyaltyAccounts loyalty, IssueOrderGiftCards issuance, ILogger<ReconcilePaymentAttempt> logger)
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
            return await TryIssueAsync(userId, new(attempt, order.Status), cancellationToken);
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

        var reconciled = await transaction.RunAsync(async () =>
        {
            var lockedOrder = await orders.LockForPaymentAsync(userId, order, cancellationToken);
            var (recorded, applied) = await attempts.ApplyOutcomeAsync(attempt, outcome.Status, cancellationToken);
            if (!applied)
            {
                return new ReconciledPaymentAttempt(recorded, lockedOrder.Status);
            }

            var succeeded = recorded.Status == PaymentStatus.Succeeded;
            var orderStatus = await orders.ApplyPaymentOutcomeAsync(lockedOrder, succeeded, cancellationToken);
            if (lockedOrder.Points > 0)
            {
                await loyalty.SettleReservationAsync(new(userId, recorded.PaymentAttemptId, succeeded), cancellationToken);
            }

            return new ReconciledPaymentAttempt(recorded, orderStatus);
        }, cancellationToken);

        return await TryIssueAsync(userId, reconciled, cancellationToken);
    }

    private async Task<ReconciledPaymentAttempt> TryIssueAsync(
        Guid userId, ReconciledPaymentAttempt result, CancellationToken cancellationToken)
    {
        if (result.Attempt.Status != PaymentStatus.Succeeded || result.OrderStatus != OrderStatus.Paid)
        {
            return result;
        }

        try
        {
            var issued = await issuance.ExecuteAsync(userId, result.Attempt.OrderId, cancellationToken);
            return issued is null ? result : result with { OrderStatus = issued.OrderStatus };
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Gift Card Issuance did not finish for order {OrderId}.", result.Attempt.OrderId);
            return result;
        }
    }
}
