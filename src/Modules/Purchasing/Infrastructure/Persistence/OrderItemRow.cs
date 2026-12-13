namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

internal sealed class OrderItemRow
{
    public Guid OrderId { get; init; }
    public int Amount { get; init; }
    public int Quantity { get; init; }
}
