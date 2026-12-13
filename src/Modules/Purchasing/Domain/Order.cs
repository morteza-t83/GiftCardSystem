using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Purchasing.Domain;

internal static class Order
{
    public static OrderStatus ApplyPaymentOutcome(OrderStatus current, bool succeeded)
    {
        if (current != OrderStatus.AwaitingPayment)
        {
            throw new InvalidOperationException("The order is no longer awaiting payment.");
        }

        return succeeded ? OrderStatus.Paid : current;
    }
}
