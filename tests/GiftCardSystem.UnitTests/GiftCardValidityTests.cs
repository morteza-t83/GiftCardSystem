using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.GiftCards.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class GiftCardValidityTests
{
    [Theory]
    [InlineData(-1, GiftCardStatus.Active)]
    [InlineData(0, GiftCardStatus.Expired)]
    [InlineData(1, GiftCardStatus.Expired)]
    public void StatusAt_ShouldDeriveValidity_WhenTimeMovesAcrossExpiration(long offsetTicks, GiftCardStatus expected)
    {
        // Arrange
        var expiresAt = new DateTimeOffset(2029, 2, 28, 12, 0, 0, TimeSpan.Zero);

        // Act
        var status = GiftCardValidity.StatusAt(expiresAt, expiresAt.AddTicks(offsetTicks));

        // Assert
        Assert.Equal(expected, status);
    }
}
