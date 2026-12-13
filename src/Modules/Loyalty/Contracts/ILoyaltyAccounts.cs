namespace GiftCardSystem.Loyalty.Contracts;

public interface ILoyaltyAccounts
{
    long ConvertPointsToDiscount(int points);
    Task<bool> HasAvailablePointsAsync(Guid userId, int points, CancellationToken cancellationToken);
    Task<bool> TryReserveAsync(ReservePointsCommand command, CancellationToken cancellationToken);
    Task SettleReservationAsync(SettlePointReservationCommand command, CancellationToken cancellationToken);
    int CalculatePurchasePoints(long paidAmount);
    Task AwardPurchasePointsAsync(Guid userId, long paidAmount, CancellationToken cancellationToken);
    Task CreateAsync(Guid userId, CancellationToken cancellationToken);
    Task<LoyaltyAccountInfo?> FindAsync(Guid userId, CancellationToken cancellationToken);
}
