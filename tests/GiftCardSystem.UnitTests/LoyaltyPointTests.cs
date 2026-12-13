using GiftCardSystem.Loyalty.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class LoyaltyPointTests
{
    [Fact]
    public void ToDiscount_ShouldConvertExactly_WhenPointCountIsAtTheIntegerLimit()
    {
        // Arrange
        var points = int.MaxValue;

        // Act
        var discount = LoyaltyPoint.ToDiscount(points);

        // Assert
        Assert.Equal(214_748_364_700L, discount);
    }

    [Theory]
    [InlineData(21_000, 4)]
    [InlineData(4_999, 0)]
    public void ForPurchase_ShouldAwardOnlyWholePoints_WhenPaidAmountHasRemainder(long paidAmount, int expected)
    {
        // Arrange
        var actualPaid = paidAmount;

        // Act
        var points = LoyaltyPoint.ForPurchase(actualPaid);

        // Assert
        Assert.Equal(expected, points);
    }
}
