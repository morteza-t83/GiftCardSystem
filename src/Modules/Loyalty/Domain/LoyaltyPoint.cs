namespace GiftCardSystem.Loyalty.Domain;

internal static class LoyaltyPoint
{
    public static long ToDiscount(int points)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(points);
        return points * 100L;
    }
}
