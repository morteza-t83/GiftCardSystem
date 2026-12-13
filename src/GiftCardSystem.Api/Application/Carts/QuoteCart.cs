using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Api.Application.Carts;

internal sealed class QuoteCart(ILoyaltyAccounts loyalty, ICarts carts)
{
    public async Task<(CartQuoteResult Pricing, bool InsufficientPoints)> ExecuteAsync(
        QuoteCartCommand command, CancellationToken cancellationToken)
    {
        var discount = loyalty.ConvertPointsToDiscount(command.Points);
        var pricing = await carts.QuoteAsync(new(command.UserId, command.CartId, discount), cancellationToken);
        if (pricing.Error is not null || command.Points == 0)
        {
            return (pricing, false);
        }

        var hasAvailablePoints = await loyalty.HasAvailablePointsAsync(command.UserId, command.Points, cancellationToken);
        return (pricing, !hasAvailablePoints);
    }
}
