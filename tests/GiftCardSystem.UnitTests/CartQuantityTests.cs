using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class CartQuantityTests
{
    [Fact]
    public void Thirty_is_allowed_and_an_extra_card_is_rejected_across_amounts()
    {
        var cart = new Cart(false, []);
        Assert.Equal(30, cart.Add(10_000, 30).After?.Quantity);
        Assert.Equal(CartError.CartQuantityLimitExceeded, cart.Add(20_000, 1).Error);
    }

    [Fact]
    public void Adding_the_same_amount_preserves_item_identity_and_combines_quantities()
    {
        var cart = new Cart(false, []);
        var first = cart.Add(10_000, 4).After!;
        Assert.Equal(first with { Quantity = 6 }, cart.Add(10_000, 2).After);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Nonpositive_quantities_are_rejected(int quantity)
    {
        var item = new CartItem(Guid.NewGuid(), 10_000, 1);
        var cart = new Cart(false, [item]);
        Assert.Equal(CartError.InvalidQuantity, cart.Add(20_000, quantity).Error);
        Assert.Equal(CartError.InvalidQuantity, cart.SetQuantity(item.ItemId, quantity).Error);
    }

    [Fact]
    public void A_pending_payment_prevents_all_item_changes()
    {
        var item = new CartItem(Guid.NewGuid(), 10_000, 1);
        var cart = new Cart(true, [item]);
        Assert.Equal(CartError.CartPaymentInProgress, cart.Add(20_000, 1).Error);
        Assert.Equal(CartError.CartPaymentInProgress, cart.SetQuantity(item.ItemId, 2).Error);
        Assert.Equal(CartError.CartPaymentInProgress, cart.Remove(item.ItemId).Error);
    }
}
