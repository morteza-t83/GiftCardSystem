using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class CartPricingTests
{
    [Fact]
    public void Quote_ShouldApplyFivePercentFee_WhenCartContainsMultipleItems()
    {
        // Arrange
        CartItem[] items = [new(Guid.NewGuid(), 10_000, 2), new(Guid.NewGuid(), 11_000, 3)];

        // Act
        var result = CartPricing.Quote(items, 0);

        // Assert
        Assert.Equal(new CartQuoteInfo(53_000, 2_650, 0, 55_650), result.Quote);
    }

    [Fact]
    public void Quote_ShouldAcceptDiscount_WhenDiscountEqualsHalfOfTotalWithFee()
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 12_000, 1);

        // Act
        var result = CartPricing.Quote([item], 6_300);

        // Assert
        Assert.Equal(new CartQuoteInfo(12_000, 600, 6_300, 6_300), result.Quote);
    }

    [Fact]
    public void Quote_ShouldRejectDiscount_WhenDiscountExceedsHalfOfTotalWithFee()
    {
        // Arrange
        var item = new CartItem(Guid.NewGuid(), 10_000, 1);

        // Act
        var result = CartPricing.Quote([item], 5_251);

        // Assert
        Assert.Equal(CartError.DiscountCapExceeded, result.Error);
    }
}
