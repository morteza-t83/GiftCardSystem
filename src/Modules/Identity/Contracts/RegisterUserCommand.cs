namespace GiftCardSystem.Identity.Contracts;

public sealed record RegisterUserCommand(string Username, string Password, string? Email);
