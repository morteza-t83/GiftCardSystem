using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Purchasing.Application;

internal sealed class Orders(PurchasingDbContext database) : IOrders
{
    public async Task<StartOrderResult> StartAsync(StartOrderCommand command, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Starting an order requires the Checkout transaction.");
        }

        var cart = await database.LockCartAsync(command.UserId, command.CartId, cancellationToken);
        if (cart is null)
        {
            return new(CartError.CartNotFound);
        }

        var items = await database.ReadCartItemsAsync(cart.CartId, cancellationToken);
        var pricing = new Cart(cart.PaymentInProgress, items).QuoteCheckout();
        if (pricing.Error is { } error)
        {
            return new(error);
        }

        var price = pricing.Quote!;
        var order = new OrderRow
        {
            OrderId = Guid.NewGuid(),
            CartId = cart.CartId,
            UserId = cart.UserId,
            Status = OrderStatus.AwaitingPayment,
            CardTotal = price.CardTotal,
            Fee = price.Fee,
            Points = 0,
            Discount = price.Discount,
            PayableAmount = price.PayableAmount,
            Items = items.Select(item => new OrderItemRow { Amount = item.Amount, Quantity = item.Quantity }).ToList()
        };

        // The cart lock protects initial creation of both the Order and OrderPayment.
        await database.Carts.Where(row => row.CartId == cart.CartId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.PaymentInProgress, true), cancellationToken);
        database.Orders.Add(order);
        await database.SaveChangesAsync(cancellationToken);
        return new(Order: ToInfo(order));
    }

    public async Task<OrderInfo?> FindAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        var order = await ReadOwnedOrders(userId).SingleOrDefaultAsync(row => row.OrderId == orderId, cancellationToken);
        return order is null ? null : ToInfo(order);
    }

    public async Task<IReadOnlyList<OrderInfo>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var orders = await ReadOwnedOrders(userId).OrderBy(row => row.OrderId).ToListAsync(cancellationToken);
        return orders.Select(ToInfo).ToArray();
    }

    private IQueryable<OrderRow> ReadOwnedOrders(Guid userId) =>
        database.Orders.AsNoTracking().Where(row => row.UserId == userId).Include(row => row.Items);

    private static OrderInfo ToInfo(OrderRow order) => new(order.OrderId, order.CartId, order.Status,
        order.CardTotal, order.Fee, order.Points, order.Discount, order.PayableAmount,
        order.Items.OrderBy(item => item.Amount).Select(item => new OrderItemInfo(item.Amount, item.Quantity)).ToArray());
}
