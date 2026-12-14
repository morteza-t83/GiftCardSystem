using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Purchasing.Application;

internal sealed class Carts(PurchasingDbContext database) : ICarts
{
    public async Task<CartInfo> CreateAsync(Guid userId, CancellationToken cancellationToken)
    {
        var cart = new CartRow { CartId = Guid.NewGuid(), UserId = userId };
        database.Carts.Add(cart);
        await database.SaveChangesAsync(cancellationToken);
        return ToInfo(cart);
    }

    public async Task<IReadOnlyList<CartInfo>> ListAsync(Guid userId, CancellationToken cancellationToken)
    {
        var carts = await ReadOwnedCarts(userId).OrderBy(cart => cart.CartId).ToListAsync(cancellationToken);
        return carts.Select(ToInfo).ToArray();
    }

    public async Task<CartInfo?> FindAsync(Guid userId, Guid cartId, CancellationToken cancellationToken)
    {
        var cart = await FindOwnedCartAsync(userId, cartId, cancellationToken);
        return cart is null ? null : ToInfo(cart);
    }

    public async Task<CartQuoteResult> QuoteAsync(PriceCartCommand command, CancellationToken cancellationToken)
    {
        var cart = await FindOwnedCartAsync(command.UserId, command.CartId, cancellationToken);
        return cart is null
            ? new(CartError.CartNotFound)
            : CartPricing.Quote(cart.Items.Select(item => new CartItem(item.ItemId, item.Amount, item.Quantity)),
                command.Discount);
    }

    public Task<CartChangeResult> AddItemAsync(AddCartItemCommand command, bool isValidAmount,
        CancellationToken cancellationToken) =>
        ChangeAsync(command.UserId, command.CartId, cart => AddItem(cart, command, isValidAmount), cancellationToken);

    public Task<CartError?> CheckAddItemAsync(AddCartItemCommand command, bool isValidAmount,
        CancellationToken cancellationToken) =>
        CheckChangeAsync(command.UserId, command.CartId, cart => AddItem(cart, command, isValidAmount), cancellationToken);

    public Task<CartError?> CheckSetItemQuantityAsync(SetCartItemQuantityCommand command, CancellationToken cancellationToken) =>
        CheckChangeAsync(command.UserId, command.CartId, cart => cart.SetQuantity(command.ItemId, command.Quantity),
            cancellationToken);

    public Task<CartChangeResult> SetItemQuantityAsync(SetCartItemQuantityCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.UserId, command.CartId, cart => cart.SetQuantity(command.ItemId, command.Quantity), cancellationToken);

    public Task<CartChangeResult> RemoveItemAsync(RemoveCartItemCommand command, CancellationToken cancellationToken) =>
        ChangeAsync(command.UserId, command.CartId, cart => cart.Remove(command.ItemId), cancellationToken);

    private static CartItemChange AddItem(Cart cart, AddCartItemCommand command, bool isValidAmount) =>
        isValidAmount ? cart.Add(command.Amount, command.Quantity) : new(CartError.InvalidGiftCardAmount);

    private async Task<CartError?> CheckChangeAsync(Guid userId, Guid cartId, Func<Cart, CartItemChange> check,
        CancellationToken cancellationToken)
    {
        var cart = await FindOwnedCartAsync(userId, cartId, cancellationToken);
        if (cart is null)
        {
            return CartError.CartNotFound;
        }

        return check(new Cart(cart.PaymentInProgress,
            cart.Items.Select(item => new CartItem(item.ItemId, item.Amount, item.Quantity)))).Error;
    }

    private async Task<CartChangeResult> ChangeAsync(Guid userId, Guid cartId,
        Func<Cart, CartItemChange> change, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var row = await database.LockCartAsync(userId, cartId, cancellationToken);
        if (row is null)
        {
            return new(CartError.CartNotFound);
        }

        var items = await database.ReadCartItemsAsync(cartId, cancellationToken);
        var (error, before, after) = change(new Cart(row.PaymentInProgress, items));
        if (error is not null)
        {
            return new(error);
        }

        await PersistItemAsync(cartId, before, after, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(Item: after is null ? null : new CartItemInfo(after.ItemId, after.Amount, after.Quantity));
    }

    private async Task PersistItemAsync(Guid cartId, CartItem? before, CartItem? after,
        CancellationToken cancellationToken)
    {
        if (before is not null)
        {
            var matchingItem = database.CartItems.Where(row => row.CartId == cartId && row.ItemId == before.ItemId);
            if (after is null)
            {
                await matchingItem.ExecuteDeleteAsync(cancellationToken);
            }
            else
            {
                await matchingItem.ExecuteUpdateAsync(
                    update => update.SetProperty(row => row.Quantity, after.Quantity), cancellationToken);
            }
            return;
        }

        var item = after ?? throw new InvalidOperationException("A cart item change must identify an item.");
        var entry = database.CartItems.Add(new CartItemRow
        {
            CartId = cartId,
            ItemId = item.ItemId,
            Amount = item.Amount,
            Quantity = item.Quantity
        });
        try
        {
            await database.SaveChangesAsync(cancellationToken);
        }
        finally
        {
            entry.State = EntityState.Detached;
        }
    }

    private IQueryable<CartRow> ReadOwnedCarts(Guid userId) =>
        database.Carts.AsNoTracking().Where(cart => cart.UserId == userId).Include(cart => cart.Items);

    private Task<CartRow?> FindOwnedCartAsync(Guid userId, Guid cartId, CancellationToken cancellationToken) =>
        ReadOwnedCarts(userId).SingleOrDefaultAsync(cart => cart.CartId == cartId, cancellationToken);

    private static CartInfo ToInfo(CartRow cart) => new(cart.CartId, !cart.PaymentInProgress,
        cart.Items.OrderBy(item => item.Amount).Select(ToInfo).ToArray());

    private static CartItemInfo ToInfo(CartItemRow item) => new(item.ItemId, item.Amount, item.Quantity);
}
