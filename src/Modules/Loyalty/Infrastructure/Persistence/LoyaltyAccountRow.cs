namespace GiftCardSystem.Loyalty.Infrastructure.Persistence;

internal sealed record LoyaltyAccountRow(Guid UserId, int Balance, int ReservedPoints);
