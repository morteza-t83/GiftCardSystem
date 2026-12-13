namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

internal sealed class CartRow
{
    public Guid CartId { get; init; }
    public Guid UserId { get; init; }
    public bool PaymentInProgress { get; set; }
    public List<CartItemRow> Items { get; } = [];
}
