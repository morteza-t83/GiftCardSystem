namespace GiftCardSystem.Identity.Contracts.Registration;

public sealed record RegistrationResult(UserInfo? User, AccountError? Error);
