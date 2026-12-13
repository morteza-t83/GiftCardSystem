using GiftCardSystem.Identity.Contracts.Registration;

namespace GiftCardSystem.Identity.Contracts;

public interface IUserAccounts
{
    Task<RegistrationResult> RegisterAsync(RegisterUserCommand command);
    Task<UserInfo?> CheckCredentialsAsync(LoginCredentials credentials);
    Task<UserInfo?> FindAsync(Guid userId);
    Task<AccountError?> SetEmailAsync(SetNotificationEmailCommand command);
}
