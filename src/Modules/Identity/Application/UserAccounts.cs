using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Identity.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GiftCardSystem.Identity.Application;

internal sealed class UserAccounts(UserManager<User> users) : IUserAccounts
{
    public async Task<RegistrationResult> RegisterAsync(string? username, string? password, string? email)
    {
        if (!HasCredentialInput(username, password))
        {
            return new(null, new("InvalidRegistration", "Enter a valid username and password."));
        }

        if (!IsValidEmail(email))
        {
            return new(null, InvalidEmail);
        }

        var user = new User { Id = Guid.NewGuid(), UserName = username, Email = email };
        try
        {
            var result = await users.CreateAsync(user, password);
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

    public async Task<UserInfo?> CheckCredentialsAsync(string? username, string? password)
    {
        if (!HasCredentialInput(username, password))
        {
            return null;
        }

        var user = await users.FindByNameAsync(username);
        return user is not null && await users.CheckPasswordAsync(user, password) ? ToInfo(user) : null;
    }

    public async Task<UserInfo?> FindAsync(Guid userId)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        return user is null ? null : ToInfo(user);
    }

    public async Task<AccountError?> SetEmailAsync(Guid userId, string? email)
    {
        if (!IsValidEmail(email))
        {
            return InvalidEmail;
        }

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return new("UserNotFound", "The user was not found.");
        }

        var result = await users.SetEmailAsync(user, email);
        if (result.Succeeded)
        {
            return null;
        }

        return result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.ConcurrencyFailure))
            ? new("AccountChanged", "The account was updated by another request. Try again.")
            : InvalidEmail;
    }

    private static bool HasCredentialInput(
        [NotNullWhen(true)] string? username, [NotNullWhen(true)] string? password) =>
        !string.IsNullOrWhiteSpace(username) && username.Length <= 256 && !string.IsNullOrEmpty(password);

    private static bool IsValidEmail(string? email) =>
        email is null || (email.Length <= 256 && new EmailAddressAttribute().IsValid(email));

    private static AccountError RegistrationError(IdentityResult result) =>
        result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.DuplicateUserName))
            ? DuplicateUsername
            : new("InvalidRegistration", string.Join(" ", result.Errors.Select(error => error.Description)));

    private static UserInfo ToInfo(User user) => new(user.Id, user.UserName!, user.Email);

    private static AccountError InvalidEmail => new("InvalidEmail", "Enter a valid notification email or use null to remove it.");
    private static AccountError DuplicateUsername => new("DuplicateUsername", "That username is already in use.");
}
