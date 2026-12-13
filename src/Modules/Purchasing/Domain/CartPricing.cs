using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Purchasing.Domain;

internal static class CartPricing
{
    public static CartQuoteResult Quote(IEnumerable<CartItem> items, long discount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(discount);
        var cardTotal = items.Sum(item => (long)item.Amount * item.Quantity);
        var fee = cardTotal * 5 / 100;
        var totalWithFee = cardTotal + fee;
        return discount > totalWithFee / 2
            ? new(CartError.DiscountCapExceeded)
            : new(Quote: new(cardTotal, fee, discount, totalWithFee - discount));
    }
}
