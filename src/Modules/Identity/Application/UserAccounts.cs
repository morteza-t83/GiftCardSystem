using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Identity.Contracts.Registration;
using GiftCardSystem.Identity.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GiftCardSystem.Identity.Application;

internal sealed class UserAccounts(UserManager<IdentityUserEntity> users) : IUserAccounts
{
    public async Task<RegistrationResult> RegisterAsync(RegisterUserCommand command)
    {
        if (!AccountInputRules.HasCredentials(command.Username, command.Password))
        {
            return new(null, AccountInputRules.InvalidRegistration);
        }

        if (!AccountInputRules.IsValidEmail(command.Email))
        {
            return new(null, AccountInputRules.InvalidEmail);
        }

        var user = new IdentityUserEntity { Id = Guid.NewGuid(), UserName = command.Username, Email = command.Email };
        try
        {
            var result = await users.CreateAsync(user, command.Password);
            return result.Succeeded ? new(ToInfo(user), null) : new(null, RegistrationError(result));
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation, SchemaName: "identity", ConstraintName: "UserNameIndex"
        })
        {
            return new(null, DuplicateUsername);
        }
    }

    public async Task<UserInfo?> CheckCredentialsAsync(LoginCredentials credentials)
    {
        if (!AccountInputRules.HasCredentials(credentials.Username, credentials.Password))
        {
            return null;
        }

        var user = await users.FindByNameAsync(credentials.Username);
        return user is not null && await users.CheckPasswordAsync(user, credentials.Password) ? ToInfo(user) : null;
    }

    public async Task<UserInfo?> FindAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is null ? null : ToInfo(user);
    }

    public async Task<AccountError?> SetEmailAsync(SetNotificationEmailCommand command)
    {
        if (!AccountInputRules.IsValidEmail(command.Email))
        {
            return AccountInputRules.InvalidEmail;
        }

        var user = await users.FindByIdAsync(command.UserId.ToString());
        if (user is null)
        {
            return new("UserNotFound", "The user was not found.");
        }

        var result = await users.SetEmailAsync(user, command.Email);
        if (result.Succeeded)
        {
            return null;
        }

        return result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure))
            ? new("AccountChanged", "The account was updated by another request. Try again.")
            : AccountInputRules.InvalidEmail;
    }

    private static AccountError RegistrationError(IdentityResult result) =>
        result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName))
            ? DuplicateUsername
            : new("InvalidRegistration", string.Join(" ", result.Errors.Select(error => error.Description)));

    private static UserInfo ToInfo(IdentityUserEntity user) => new(user.Id, user.UserName!, user.Email);

    private static AccountError DuplicateUsername => new("DuplicateUsername", "That username is already in use.");
}
