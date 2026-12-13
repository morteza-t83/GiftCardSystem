using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Api.Application.Payments;

internal sealed class ReconcilePaymentAttempt(TrackOrders tracking, RecoverPaymentStart paymentStart)
{
    public async Task<PaymentAttemptInfo?> ExecuteAsync(Guid userId, Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await tracking.FindAttemptAsync(userId, attemptId, cancellationToken);
        if (attempt?.Status == PaymentStatus.Pending)
        {
            await paymentStart.TryStartAsync(attempt, cancellationToken);
        }

        return attempt;
    }
}
