using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

internal sealed class OrderRow
{
    public Guid OrderId { get; init; }
    public Guid CartId { get; init; }
    public Guid UserId { get; init; }
    public OrderStatus Status { get; init; }
    public long CardTotal { get; init; }
    public long Fee { get; init; }
    public int Points { get; init; }
    public long Discount { get; init; }
    public long PayableAmount { get; init; }
    public List<OrderItemRow> Items { get; init; } = [];
}
