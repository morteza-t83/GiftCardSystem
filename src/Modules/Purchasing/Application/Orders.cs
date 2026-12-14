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
        var purchaseCart = new Cart(cart.PaymentInProgress, items);
        var pricing = purchaseCart.BeginCheckout(command.Discount);
        if (pricing.Error is { } error)
        {
            return new(error);
        }

        var previousOrder = await LockAwaitingPaymentOrderAsync(cart, cancellationToken);

        await database.Carts.Where(row => row.CartId == cart.CartId)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.PaymentInProgress, purchaseCart.PaymentInProgress),
                cancellationToken);

        var price = pricing.Quote!;
        if (previousOrder is not null)
        {
            var previousInfo = ToInfo(previousOrder);
            var previous = ToDomain(previousInfo);
            if (!previous.TryCancelForReplacement(items, command.Points, price.Discount, cart.PaymentInProgress))
            {
                return new(Order: previousInfo);
            }

            await UpdateStatusAsync(previousInfo.Status, previous, cancellationToken);
        }

        var purchase = Order.Start(cart.CartId, command.Points, price, items);
        var order = new OrderRow
        {
            OrderId = purchase.OrderId,
            CartId = purchase.CartId,
            UserId = cart.UserId,
            Status = purchase.Status,
            CardTotal = purchase.Price.CardTotal,
            Fee = purchase.Price.Fee,
            Points = purchase.Points,
            Discount = purchase.Price.Discount,
            PayableAmount = purchase.Price.PayableAmount,
            Items = purchase.Items.Select(item => new OrderItemRow { Amount = item.Amount, Quantity = item.Quantity }).ToList()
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

        await database.LockCartAsync(userId, order.CartId, cancellationToken);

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

        var purchase = ToDomain(order);
        purchase.ApplyPaymentOutcome(succeeded);
        var cart = database.Carts.Where(row => row.CartId == order.CartId && row.PaymentInProgress);
        var affected = succeeded
            ? await cart.ExecuteDeleteAsync(cancellationToken)
            : await cart.ExecuteUpdateAsync(update => update.SetProperty(row => row.PaymentInProgress, false),
                cancellationToken);
        if (affected != 1)
        {
            throw new InvalidOperationException("The originating cart has no payment in progress.");
        }

        if (purchase.Status == order.Status)
        {
            return purchase.Status;
        }

        return await UpdateStatusAsync(order.Status, purchase, cancellationToken);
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

    public Task<OrderStatus> RecordIssuanceAsync(OrderInfo order, CancellationToken cancellationToken)
    {
        var purchase = ToDomain(order);
        purchase.RecordIssuance();
        return UpdateStatusAsync(order.Status, purchase, cancellationToken);
    }

    public Task<OrderStatus> CompleteAsync(OrderInfo order, CancellationToken cancellationToken)
    {
        var purchase = ToDomain(order);
        purchase.Complete();
        return UpdateStatusAsync(order.Status, purchase, cancellationToken);
    }

    private async Task<OrderStatus> UpdateStatusAsync(
        OrderStatus originalStatus, Order order, CancellationToken cancellationToken)
    {
        if (database.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Updating a locked order requires a transaction.");
        }

        var updated = await database.Orders.Where(row => row.OrderId == order.OrderId && row.Status == originalStatus)
            .ExecuteUpdateAsync(update => update.SetProperty(row => row.Status, order.Status), cancellationToken);
        if (updated != 1)
        {
            throw new InvalidOperationException("The locked order no longer has the expected state.");
        }

        return order.Status;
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

    private static Order ToDomain(OrderInfo order) => new(order.OrderId, order.CartId, order.Status, order.Points,
        new(order.CardTotal, order.Fee, order.Discount, order.PayableAmount),
        order.Items.Select(item => new OrderItem(item.Amount, item.Quantity)));
}
