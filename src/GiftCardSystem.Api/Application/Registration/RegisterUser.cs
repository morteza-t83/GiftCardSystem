using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Identity.Contracts.Registration;
using GiftCardSystem.Loyalty.Contracts;

namespace GiftCardSystem.Api.Application.Registration;

internal sealed class RegisterUser(
    IUserAccounts users, ILoyaltyAccounts loyalty, RegistrationTransaction transaction)
{
    public async Task<RegistrationResult> ExecuteAsync(
        RegisterUserCommand command, CancellationToken cancellationToken)
    {
        await transaction.StartAsync(cancellationToken);
        try
        {
            var result = await users.RegisterAsync(command);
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
