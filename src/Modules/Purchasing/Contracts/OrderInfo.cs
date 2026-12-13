namespace GiftCardSystem.Purchasing.Contracts;

public sealed record OrderInfo(Guid OrderId, Guid CartId, OrderStatus Status, long CardTotal, long Fee, int Points,
    long Discount, long PayableAmount, IReadOnlyList<OrderItemInfo> Items);
