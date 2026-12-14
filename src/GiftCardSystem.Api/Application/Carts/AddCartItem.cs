using GiftCardSystem.Catalog.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Carts;

internal sealed class AddCartItem(IGiftCardCatalog catalog, ICarts carts)
{
    public Task<CartError?> CheckAsync(AddCartItemCommand command, CancellationToken cancellationToken) =>
        carts.CheckAddItemAsync(command, catalog.IsValidAmount(command.Amount), cancellationToken);

    public Task<CartChangeResult> ExecuteAsync(AddCartItemCommand command, CancellationToken cancellationToken) =>
        carts.AddItemAsync(command, catalog.IsValidAmount(command.Amount), cancellationToken);
}
