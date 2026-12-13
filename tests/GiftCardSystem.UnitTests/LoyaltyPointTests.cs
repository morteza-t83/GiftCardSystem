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
}
