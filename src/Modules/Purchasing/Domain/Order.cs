using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Purchasing.Domain;

internal sealed class Order(
    Guid orderId, Guid cartId, OrderStatus status, int points, CartQuoteInfo price, IEnumerable<OrderItem> items)
{
    public Guid OrderId { get; } = orderId;
    public Guid CartId { get; } = cartId;
    public OrderStatus Status { get; private set; } = status;
    public int Points { get; } = points;
    public CartQuoteInfo Price { get; } = price;
    public IReadOnlyList<OrderItem> Items { get; } = Array.AsReadOnly(items.OrderBy(item => item.Amount).ToArray());

    public static Order Start(Guid cartId, int points, CartQuoteInfo price, IEnumerable<CartItem> cartItems)
    {
        var items = cartItems.Select(item => new OrderItem(item.Amount, item.Quantity)).ToArray();
        if (items.Length == 0 || items.Any(item => item.Quantity <= 0)
            || items.Sum(item => (long)item.Quantity) > Cart.MaximumQuantity)
        {
            throw new InvalidOperationException("An order requires positive item quantities within the cart limit.");
        }

        return new(Guid.NewGuid(), cartId, OrderStatus.AwaitingPayment, points, price, items);
    }

    public bool TryCancelForReplacement(IEnumerable<CartItem> cartItems, int chosenPoints, long discount,
        bool hasUnresolvedPayment)
    {
        if (hasUnresolvedPayment)
        {
            throw new InvalidOperationException("An order with an unresolved payment cannot be replaced.");
        }

        var sameItems = Items.SequenceEqual(cartItems.OrderBy(item => item.Amount)
            .Select(item => new OrderItem(item.Amount, item.Quantity)));
        if (Points == chosenPoints && Price.Discount == discount && sameItems)
        {
            return false;
        }

        Transition(OrderStatus.AwaitingPayment, OrderStatus.Cancelled, "Only an unpaid order can be replaced.");
        return true;
    }

    public void RecordIssuance() =>
        Transition(OrderStatus.Paid, OrderStatus.AwaitingReceiptConfirmation, "Only a paid order can record new issuance.");

    public void Complete() =>
        Transition(OrderStatus.AwaitingReceiptConfirmation, OrderStatus.Completed,
            "Only an order awaiting receipt confirmation can complete.");

    public void ApplyPaymentOutcome(bool succeeded) =>
        Transition(OrderStatus.AwaitingPayment, succeeded ? OrderStatus.Paid : OrderStatus.AwaitingPayment,
            "The order is no longer awaiting payment.");

    private void Transition(OrderStatus required, OrderStatus next, string error)
    {
        if (Status != required)
        {
            throw new InvalidOperationException(error);
        }

        Status = next;
    }
}
