namespace GiftCardSystem.Identity.Contracts;

public interface IUserAccounts
{
    Task<RegistrationResult> RegisterAsync(string? username, string? password, string? email);
    Task<UserInfo?> CheckCredentialsAsync(string? username, string? password);
    Task<UserInfo?> FindAsync(Guid userId);
    Task<AccountError?> SetEmailAsync(Guid userId, string? email);
}

public sealed record UserInfo(Guid UserId, string Username, string? Email);
public sealed record RegistrationResult(UserInfo? User, AccountError? Error);
public sealed record AccountError(string Code, string Message);
