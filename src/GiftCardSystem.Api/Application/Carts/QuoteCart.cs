using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Carts;

internal sealed class QuoteCart(ILoyaltyAccounts loyalty, ICarts carts)
{
    public Task<CartQuoteResult> ExecuteAsync(QuoteCartCommand command, CancellationToken cancellationToken)
    {
        var discount = loyalty.ConvertPointsToDiscount(command.Points);
        return carts.QuoteAsync(new(command.UserId, command.CartId, discount), cancellationToken);
    }
}
