namespace GiftCardSystem.Purchasing.Contracts;

public interface ICarts
{
    Task<CartInfo> CreateAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CartInfo>> ListAsync(Guid userId, CancellationToken cancellationToken);
    Task<CartInfo?> FindAsync(Guid userId, Guid cartId, CancellationToken cancellationToken);
    Task<CartQuoteResult> QuoteAsync(PriceCartCommand command, CancellationToken cancellationToken);
    Task<CartError?> CheckAddItemAsync(AddCartItemCommand command, bool isValidAmount, CancellationToken cancellationToken);
    Task<CartError?> CheckSetItemQuantityAsync(SetCartItemQuantityCommand command, CancellationToken cancellationToken);
    Task<CartChangeResult> AddItemAsync(AddCartItemCommand command, bool isValidAmount, CancellationToken cancellationToken);
    Task<CartChangeResult> SetItemQuantityAsync(SetCartItemQuantityCommand command, CancellationToken cancellationToken);
    Task<CartChangeResult> RemoveItemAsync(RemoveCartItemCommand command, CancellationToken cancellationToken);
}
