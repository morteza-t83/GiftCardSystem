using GiftCardSystem.Purchasing.Contracts;

namespace GiftCardSystem.Purchasing.Domain;

internal sealed class Cart(bool paymentInProgress, IEnumerable<CartItem> items)
{
    internal const int MaximumQuantity = 30;
    private readonly Dictionary<Guid, CartItem> itemsById = items.ToDictionary(item => item.ItemId);

    public bool PaymentInProgress { get; private set; } = paymentInProgress;

    public CartQuoteResult BeginCheckout(long discount)
    {
        if (PaymentInProgress)
        {
            return new(CartError.CartPaymentInProgress);
        }

        var result = itemsById.Count == 0
            ? new CartQuoteResult(CartError.CartEmpty)
            : CartPricing.Quote(itemsById.Values, discount);
        if (result.Quote is not null)
        {
            PaymentInProgress = true;
        }

        return result;
    }

    public CartItemChange Add(int amount, int quantity)
    {
        if (PaymentInProgress)
        {
            return new(CartError.CartPaymentInProgress);
        }

        var error = CheckQuantity(quantity, itemsById.Values.Sum(item => item.Quantity));
        if (error is not null)
        {
            return new(error);
        }

        var existing = itemsById.Values.SingleOrDefault(item => item.Amount == amount);
        var added = existing is null
            ? new CartItem(Guid.NewGuid(), amount, quantity)
            : existing with { Quantity = existing.Quantity + quantity };
        itemsById[added.ItemId] = added;
        return new(Before: existing, After: added);
    }

    public CartItemChange SetQuantity(Guid itemId, int quantity)
    {
        if (PaymentInProgress)
        {
            return new(CartError.CartPaymentInProgress);
        }

        if (!itemsById.TryGetValue(itemId, out var item))
        {
            return new(CartError.CartItemNotFound);
        }

        var error = CheckQuantity(quantity, itemsById.Values.Sum(value => value.Quantity) - item.Quantity);
        if (error is not null)
        {
            return new(error);
        }

        var updated = item with { Quantity = quantity };
        itemsById[itemId] = updated;
        return new(Before: item, After: updated);
    }

    public CartItemChange Remove(Guid itemId)
    {
        if (PaymentInProgress)
        {
            return new(CartError.CartPaymentInProgress);
        }

        return itemsById.Remove(itemId, out var item)
            ? new(Before: item)
            : new(CartError.CartItemNotFound);
    }

    private static CartError? CheckQuantity(int quantity, int otherQuantity)
    {
        if (quantity <= 0)
        {
            return CartError.InvalidQuantity;
        }

        return quantity > MaximumQuantity - otherQuantity ? CartError.CartQuantityLimitExceeded : null;
    }
}
