namespace GiftCardSystem.Identity.Contracts.Registration;

public sealed record RegisterUserCommand(string Username, string Password, string? Email);
