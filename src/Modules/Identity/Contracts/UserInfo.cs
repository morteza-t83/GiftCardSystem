namespace GiftCardSystem.Identity.Contracts;

public sealed record UserInfo(Guid UserId, string Username, string? Email);
