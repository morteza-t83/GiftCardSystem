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
        var attemptId = Guid.NewGuid();

        // Act
        var result = account.TryReserve(attemptId, requested);

        // Assert
        Assert.Equal(accepted ? new PointReservation(attemptId, requested, PointReservationStatus.Reserved) : null, result);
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
        var reservation = new PointReservation(Guid.NewGuid(), 10, PointReservationStatus.Reserved);

        // Act
        var settled = account.Settle(reservation, succeeded);

        // Assert
        Assert.Equal(succeeded ? PointReservationStatus.Consumed : PointReservationStatus.Released, settled.Status);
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
        var reservation = new PointReservation(Guid.NewGuid(), 10, terminal);

        // Act
        var settled = account.Settle(reservation, succeeded: consumed);

        // Assert
        Assert.Equal(reservation, settled);
        Assert.Equal(30, account.Balance);
        Assert.Equal(10, account.ReservedPoints);
    }

    [Fact]
    public void AwardPurchasePoints_ShouldIncreaseAvailableBalance_WhenPaymentHasAWholePointPortion()
    {
        // Arrange
        var account = new LoyaltyAccount(Guid.NewGuid(), balance: 30, reservedPoints: 10);

        // Act
        account.AwardPurchasePoints(12_000);

        // Assert
        Assert.Equal(32, account.Balance);
        Assert.Equal(10, account.ReservedPoints);
        Assert.Equal(22, account.AvailablePoints);
    }
}
