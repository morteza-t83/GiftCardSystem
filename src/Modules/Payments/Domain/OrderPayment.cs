using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Payments.Domain;

internal sealed class OrderPayment(PayableOrder order, IReadOnlyCollection<PaymentStatus> attemptStatuses)
{
    public PaymentAttemptInfo StartAttempt()
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(order.PayableAmount);
        if (attemptStatuses.Any(status => status != PaymentStatus.Failed))
        {
            throw new InvalidOperationException("The order has a pending or successful payment attempt.");
        }

        return new(Guid.NewGuid(), order.OrderId, order.PayableAmount, PaymentStatus.Pending);
    }

    public static PaymentStatus ApplyOutcome(PaymentStatus current, PaymentStatus outcome)
    {
        if (outcome is not (PaymentStatus.Succeeded or PaymentStatus.Failed))
        {
            throw new ArgumentOutOfRangeException(nameof(outcome));
        }

        return current == PaymentStatus.Pending ? outcome : current;
    }
}
