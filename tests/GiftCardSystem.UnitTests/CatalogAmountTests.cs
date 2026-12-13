using GiftCardSystem.Catalog.Contracts;
using GiftCardSystem.Catalog.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class CatalogAmountTests
{
    [Theory]
    [InlineData(10_000, true)]
    [InlineData(11_000, true)]
    [InlineData(10_000_000, true)]
    [InlineData(9_000, false)]
    [InlineData(10_001_000, false)]
    [InlineData(10_500, false)]
    public void Accepts_ShouldReturnExpectedResult_WhenAmountIsAtRangeOrIncrementBoundary(int amount, bool valid)
    {
        // Arrange
        var catalog = new GiftCardCatalogInfo([100_000], 10_000, 10_000_000, 1_000);

        // Act
        var result = GiftCardAmountRules.Accepts(catalog, amount);

        // Assert
        Assert.Equal(valid, result);
    }
}
