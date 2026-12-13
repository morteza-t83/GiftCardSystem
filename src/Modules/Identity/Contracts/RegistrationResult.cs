namespace GiftCardSystem.Identity.Contracts;

public sealed record RegistrationResult(UserInfo? User, AccountError? Error);
