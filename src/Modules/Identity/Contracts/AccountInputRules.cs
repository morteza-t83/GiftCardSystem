using System.ComponentModel.DataAnnotations;

namespace GiftCardSystem.Identity.Contracts;

public static class AccountInputRules
{
    public const int UsernameMaxLength = 256;
    public const int EmailMaxLength = 256;

    public static AccountError InvalidRegistration { get; } =
        new("InvalidRegistration", "Enter a valid username and password.");

    public static AccountError InvalidEmail { get; } =
        new("InvalidEmail", "Enter a valid notification email or use null to remove it.");

    public static bool HasCredentials(string? username, string? password) =>
        !string.IsNullOrWhiteSpace(username) && username.Length <= UsernameMaxLength && !string.IsNullOrEmpty(password);

    public static bool IsValidEmail(string? email) =>
        email is null || (email.Length <= EmailMaxLength && new EmailAddressAttribute().IsValid(email));
}
