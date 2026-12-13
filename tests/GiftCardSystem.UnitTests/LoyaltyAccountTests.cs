using GiftCardSystem.Loyalty.Domain;

namespace GiftCardSystem.UnitTests;

public sealed class LoyaltyAccountTests
{
    [Theory]
    [InlineData(20, true, 0)]
    [InlineData(21, false, 20)]
    public void TryReserve_ShouldRespectAvailablePoints_WhenSomePointsAreAlreadyReserved(
        int requested, bool accepted, int available)
    {
        // Arrange
        var account = new LoyaltyAccount(Guid.NewGuid(), balance: 30, reservedPoints: 10);

        // Act
        var result = account.TryReserve(requested);

        // Assert
        Assert.Equal(accepted, result);
        Assert.Equal(30, account.Balance);
        Assert.Equal(available, account.AvailablePoints);
    }

    [Theory]
    [InlineData(true, 20, 20)]
    [InlineData(false, 30, 30)]
    public void Settle_ShouldUpdateBalanceAndAvailability_WhenReservationIsActive(
        bool succeeded, int balance, int available)
    {
        // Arrange
        var account = new LoyaltyAccount(Guid.NewGuid(), balance: 30, reservedPoints: 10);

        // Act
        var status = account.Settle(10, PointReservationStatus.Reserved, succeeded);

        // Assert
        Assert.Equal(succeeded ? PointReservationStatus.Consumed : PointReservationStatus.Released, status);
        Assert.Equal(balance, account.Balance);
        Assert.Equal(0, account.ReservedPoints);
        Assert.Equal(available, account.AvailablePoints);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Settle_ShouldPreserveAccount_WhenReservationIsTerminal(bool consumed)
    {
        // Arrange
        var account = new LoyaltyAccount(Guid.NewGuid(), balance: 30, reservedPoints: 10);
        var terminal = consumed ? PointReservationStatus.Consumed : PointReservationStatus.Released;

        // Act
        var status = account.Settle(10, terminal, succeeded: consumed);

        // Assert
        Assert.Equal(terminal, status);
        Assert.Equal(30, account.Balance);
        Assert.Equal(10, account.ReservedPoints);
    }
}
