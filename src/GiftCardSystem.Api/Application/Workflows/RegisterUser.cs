using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Loyalty.Contracts;

namespace GiftCardSystem.Api.Application.Workflows;

internal sealed class RegisterUser(
    IUserAccounts users, ILoyaltyAccounts loyalty, RegistrationTransaction transaction)
{
    public async Task<RegistrationResult> ExecuteAsync(
        string? username, string? password, string? email, CancellationToken cancellationToken)
    {
        await transaction.StartAsync(cancellationToken);
        try
        {
            var result = await users.RegisterAsync(username, password, email);
            if (result.User is { } user)
            {
                await loyalty.CreateAsync(user.UserId, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }

            return result;
        }
        finally
        {
            await transaction.RollbackAsync();
        }
    }
}
