namespace GiftCardSystem.Purchasing.Contracts;

public interface ICarts
{
    Task<CartInfo> CreateAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CartInfo>> ListAsync(Guid userId, CancellationToken cancellationToken);
    Task<CartInfo?> FindAsync(Guid userId, Guid cartId, CancellationToken cancellationToken);
    Task<CartQuoteResult> QuoteAsync(PriceCartCommand command, CancellationToken cancellationToken);
    Task<CartChangeResult> AddItemAsync(AddCartItemCommand command, Func<int, bool> acceptsAmount, CancellationToken cancellationToken);
    Task<CartChangeResult> SetItemQuantityAsync(SetCartItemQuantityCommand command, CancellationToken cancellationToken);
    Task<CartChangeResult> RemoveItemAsync(RemoveCartItemCommand command, CancellationToken cancellationToken);
}
