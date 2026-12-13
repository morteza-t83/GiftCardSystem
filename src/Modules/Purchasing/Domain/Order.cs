using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Purchasing.Domain;

internal static class Order
{
    public static bool HasSameTerms(OrderInfo order, IEnumerable<CartItem> items, int points, long discount) =>
        order.Points == points && order.Discount == discount
        && order.Items.Select(item => (item.Amount, item.Quantity))
            .SequenceEqual(items.OrderBy(item => item.Amount).Select(item => (item.Amount, item.Quantity)));

    public static OrderStatus ApplyPaymentOutcome(OrderStatus current, bool succeeded)
    {
        if (current != OrderStatus.AwaitingPayment)
        {
            throw new InvalidOperationException("The order is no longer awaiting payment.");
        }

        return succeeded ? OrderStatus.Paid : current;
    }
}
