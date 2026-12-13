namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

internal sealed class CartItemRow
{
    public Guid ItemId { get; init; }
    public Guid CartId { get; init; }
    public int Amount { get; init; }
    public int Quantity { get; set; }
}
