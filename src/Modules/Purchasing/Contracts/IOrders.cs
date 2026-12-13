namespace GiftCardSystem.Purchasing.Contracts;

public interface IOrders
{
    Task<StartOrderResult> StartAsync(StartOrderCommand command, CancellationToken cancellationToken);
    Task<OrderInfo?> FindAsync(Guid userId, Guid orderId, CancellationToken cancellationToken);
    Task<IReadOnlyList<OrderInfo>> ListAsync(Guid userId, CancellationToken cancellationToken);
    Task<OrderInfo> LockForPaymentAsync(Guid userId, OrderInfo order, CancellationToken cancellationToken);
    Task<OrderInfo?> LockOwnedAsync(Guid userId, Guid orderId, CancellationToken cancellationToken);
    Task<OrderStatus> RecordIssuanceAsync(OrderInfo order, CancellationToken cancellationToken);
    Task<OrderStatus> CompleteAsync(OrderInfo order, CancellationToken cancellationToken);
    Task<OrderStatus> ApplyPaymentOutcomeAsync(OrderInfo order, bool succeeded, CancellationToken cancellationToken);
}
