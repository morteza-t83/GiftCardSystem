using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class CartQuantityTests
{
    [Fact]
    public void Thirty_is_allowed_and_an_extra_card_is_rejected_across_amounts()
    {
        // Arrange
        var cart = new Cart(false, []);

        // Act
        var accepted = cart.Add(10_000, 30);
        var rejected = cart.Add(20_000, 1);

        // Assert
        Assert.Equal(30, accepted.After?.Quantity);
        Assert.Equal(CartError.CartQuantityLimitExceeded, rejected.Error);
    }

    [Fact]
    public void Adding_the_same_amount_preserves_item_identity_and_combines_quantities()
    {
        // Arrange
        var cart = new Cart(false, []);

        // Act
        var first = cart.Add(10_000, 4).After!;
        var combined = cart.Add(10_000, 2).After;

        // Assert
        Assert.Equal(first with { Quantity = 6 }, combined);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Nonpositive_quantities_are_rejected(int quantity)
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 1);
        var cart = new Cart(false, [item]);

        // Act
        var add = cart.Add(20_000, quantity);
        var update = cart.SetQuantity(item.ItemId, quantity);

        // Assert
        Assert.Equal(CartError.InvalidQuantity, add.Error);
        Assert.Equal(CartError.InvalidQuantity, update.Error);
    }

    [Fact]
    public void A_pending_payment_prevents_all_item_changes()
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 1);
        var cart = new Cart(true, [item]);

        // Act
        var add = cart.Add(20_000, 1);
        var update = cart.SetQuantity(item.ItemId, 2);
        var remove = cart.Remove(item.ItemId);

        // Assert
        Assert.Equal(CartError.CartPaymentInProgress, add.Error);
        Assert.Equal(CartError.CartPaymentInProgress, update.Error);
        Assert.Equal(CartError.CartPaymentInProgress, remove.Error);
    }
}
