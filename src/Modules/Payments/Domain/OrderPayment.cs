using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Payments.Domain;

internal sealed class OrderPayment(Guid orderId)
{
    public PaymentAttempt StartAttempt(long payableAmount, IReadOnlyCollection<PaymentStatus> attemptStatuses)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(payableAmount);
        if (attemptStatuses.Any(status => status != PaymentStatus.Failed))
        {
            throw new InvalidOperationException("The order has a pending or successful payment attempt.");
        }

        return new(Guid.NewGuid(), orderId, payableAmount, PaymentStatus.Pending);
    }

    public PaymentAttempt ApplyOutcome(PaymentAttempt attempt, PaymentStatus outcome)
    {
        if (attempt.OrderId != orderId)
        {
            throw new InvalidOperationException("The attempt must belong to this order payment.");
        }

        if (outcome is not (PaymentStatus.Succeeded or PaymentStatus.Failed))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        return attempt.Status == PaymentStatus.Pending ? attempt with { Status = outcome } : attempt;
    }
}
