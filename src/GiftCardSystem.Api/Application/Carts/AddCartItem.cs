using GiftCardSystem.Catalog.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Carts;

internal sealed class AddCartItem(IGiftCardCatalog catalog, ICarts carts)
{
    public Task<CartChangeResult> ExecuteAsync(AddCartItemCommand command, CancellationToken cancellationToken) =>
        carts.AddItemAsync(command, catalog.IsValidAmount(command.Amount), cancellationToken);
}
