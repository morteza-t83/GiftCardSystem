using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class CartQuantityTests
{
    [Fact]
    public void Add_ShouldAcceptThirtyCards_WhenCartIsEmpty()
    {
        // Arrange
        var cart = new Cart(false, []);

        // Act
        var result = cart.Add(10_000, 30);

        // Assert
        Assert.Equal(30, result.After?.Quantity);
    }

    [Fact]
    public void Add_ShouldRejectThirtyFirstCard_WhenCartAlreadyContainsThirtyAcrossAmounts()
    {
        // Arrange
        var existingItem = new CartItem(Guid.NewGuid(), 10_000, 29);
        var cart = new Cart(false, [existingItem, new CartItem(Guid.NewGuid(), 20_000, 1)]);

        // Act
        var result = cart.Add(30_000, 1);

        // Assert
        Assert.Equal(CartError.CartQuantityLimitExceeded, result.Error);
    }

    [Fact]
    public void Add_ShouldCombineQuantity_WhenAmountAlreadyExists()
    {
        // Arrange
        var existingItem = new CartItem(Guid.NewGuid(), 10_000, 4);
        var cart = new Cart(false, [existingItem]);

        // Act
        var result = cart.Add(10_000, 2);

        // Assert
        Assert.Equal(existingItem with { Quantity = 6 }, result.After);
    }

    [Fact]
    public void SetQuantity_ShouldRejectQuantity_WhenItemAndUpdateWouldExceedLimit()
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 29);
        var otherItem = new CartItem(Guid.NewGuid(), 20_000, 1);
        var cart = new Cart(false, [item, otherItem]);

        // Act
        var result = cart.SetQuantity(item.ItemId, 30);

        // Assert
        Assert.Equal(CartError.CartQuantityLimitExceeded, result.Error);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Add_ShouldRejectQuantity_WhenQuantityIsNotPositive(int quantity)
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 1);
        var cart = new Cart(false, [item]);

        // Act
        var add = cart.Add(20_000, quantity);

        // Assert
        Assert.Equal(CartError.InvalidQuantity, add.Error);
    }

    [Fact]
    public void Add_ShouldRejectChange_WhenPaymentIsInProgress()
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 1);
        var cart = new Cart(true, [item]);

        // Act
        var add = cart.Add(20_000, 1);

        // Assert
        Assert.Equal(CartError.CartPaymentInProgress, add.Error);
    }

    [Fact]
    public void SetQuantity_ShouldUpdateQuantity_WhenQuantityIsValid()
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 2);
        var cart = new Cart(false, [item]);

        // Act
        var result = cart.SetQuantity(item.ItemId, 3);

        // Assert
        Assert.Equal(item with { Quantity = 3 }, result.After);
    }

    [Fact]
    public void Remove_ShouldRemoveItem_WhenItemExists()
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 2);
        var cart = new Cart(false, [item]);

        // Act
        var result = cart.Remove(item.ItemId);

        // Assert
        Assert.Equal(item, result.Before);
    }
}
