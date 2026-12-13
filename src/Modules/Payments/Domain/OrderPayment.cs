using GiftCardSystem.Payments.Contracts;

namespace GiftCardSystem.Payments.Domain;

internal sealed class OrderPayment
{
    public PaymentAttemptInfo InitialAttempt { get; }

    public OrderPayment(PayableOrder order)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(order.PayableAmount);
        InitialAttempt = new(Guid.NewGuid(), order.OrderId, order.PayableAmount, PaymentStatus.Pending);
    }
}
