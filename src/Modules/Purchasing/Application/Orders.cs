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

        var previousOrder = await LockAwaitingPaymentOrderAsync(cart, cancellationToken);

        // Outcome reconciliation clears this restriction under the same cart lock.
        await database.Carts.Where(row => row.CartId == cart.CartId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.PaymentInProgress, true), cancellationToken);

        const int points = 0;
        var price = pricing.Quote!;
        if (previousOrder is not null)
        {
            var previous = ToInfo(previousOrder);
            if (Order.HasSameTerms(previous, items, points, price.Discount))
            {
                return new(Order: previous);
            }

            await database.Orders.Where(row => row.OrderId == previousOrder.OrderId)
                .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, OrderStatus.Cancelled),
                    cancellationToken);
        }

        var order = new OrderRow
        {
            OrderId = Guid.NewGuid(),
            CartId = cart.CartId,
            UserId = cart.UserId,
            Status = OrderStatus.AwaitingPayment,
            CardTotal = price.CardTotal,
            Fee = price.Fee,
            Points = points,
            Discount = price.Discount,
            PayableAmount = price.PayableAmount,
            Items = items.Select(item => new OrderItemRow { Amount = item.Amount, Quantity = item.Quantity }).ToList()
        };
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

    public async Task<OrderInfo> LockForPaymentAsync(Guid userId, OrderInfo order, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Locking a purchase requires the payment outcome transaction.");
        }

        if (await database.LockCartAsync(userId, order.CartId, cancellationToken) is null)
        {
            throw new InvalidOperationException("The payment's originating cart was not found.");
        }

        var matches = await database.Orders.FromSql($"""
            SELECT * FROM purchasing."Orders"
            WHERE "OrderId" = {order.OrderId} AND "CartId" = {order.CartId} AND "UserId" = {userId}
            FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        return order with { Status = matches.Single().Status };
    }

    public async Task<OrderStatus> ApplyPaymentOutcomeAsync(
        OrderInfo order, bool succeeded, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Applying a payment outcome requires a transaction.");
        }

        var status = Order.ApplyPaymentOutcome(order.Status, succeeded);
        var unlocked = await database.Carts.Where(row => row.CartId == order.CartId && row.PaymentInProgress)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.PaymentInProgress, false), cancellationToken);
        if (unlocked != 1)
        {
            throw new InvalidOperationException("The originating cart has no payment in progress.");
        }

        if (status == order.Status)
        {
            return status;
        }

        await database.Orders.Where(row => row.OrderId == order.OrderId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status), cancellationToken);
        // Checkout snapshots every cart item and blocks edits until this outcome commits.
        await database.CartItems.Where(row => row.CartId == order.CartId).ExecuteDeleteAsync(cancellationToken);
        return status;
    }

    public async Task<OrderInfo?> LockOwnedAsync(Guid userId, Guid orderId, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Locking an owned order requires a transaction.");
        }

        var matches = await database.Orders.FromSql($"""
            SELECT * FROM purchasing."Orders"
            WHERE "OrderId" = {orderId} AND "UserId" = {userId}
            FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        return matches.Count == 0 ? null : await FindAsync(userId, orderId, cancellationToken);
    }

    public Task<OrderStatus> RecordIssuanceAsync(OrderInfo order, CancellationToken cancellationToken) =>
        UpdateStatusAsync(order, Order.RecordIssuance(order.Status), cancellationToken);

    public Task<OrderStatus> CompleteAsync(OrderInfo order, CancellationToken cancellationToken) =>
        UpdateStatusAsync(order, Order.Complete(order.Status), cancellationToken);

    private async Task<OrderStatus> UpdateStatusAsync(
        OrderInfo order, OrderStatus status, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Updating a locked order requires a transaction.");
        }

        var updated = await database.Orders.Where(row => row.OrderId == order.OrderId && row.Status == order.Status)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, status), cancellationToken);
        if (updated != 1)
        {
            throw new InvalidOperationException("The locked order no longer has the expected state.");
        }

        return status;
    }

    private async Task<OrderRow?> LockAwaitingPaymentOrderAsync(CartRow cart, CancellationToken cancellationToken)
    {
        var awaitingPayment = (int)OrderStatus.AwaitingPayment;
        var matches = await database.Orders.FromSql($"""
            SELECT * FROM purchasing."Orders"
            WHERE "CartId" = {cart.CartId} AND "UserId" = {cart.UserId} AND "Status" = {awaitingPayment}
            FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        var order = matches.SingleOrDefault();
        return order is null
            ? null
            : await ReadOwnedOrders(cart.UserId).SingleAsync(row => row.OrderId == order.OrderId, cancellationToken);
    }

    private IQueryable<OrderRow> ReadOwnedOrders(Guid userId) =>
        database.Orders.AsNoTracking().Where(row => row.UserId == userId).Include(row => row.Items);

    private static OrderInfo ToInfo(OrderRow order) => new(order.OrderId, order.CartId, order.Status,
        order.CardTotal, order.Fee, order.Points, order.Discount, order.PayableAmount,
        order.Items.OrderBy(item => item.Amount).Select(item => new OrderItemInfo(item.Amount, item.Quantity)).ToArray());
}
