using GiftCardSystem.Identity.Infrastructure;
using GiftCardSystem.Loyalty.Infrastructure;

namespace GiftCardSystem.Api.Composition;

internal static class DatabaseMigrationExtensions
{
    public static async Task ApplyModuleMigrationsAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var cancellationToken = app.Lifetime.ApplicationStopping;
        await scope.ServiceProvider.GetRequiredService<IdentityDatabase>().MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<LoyaltyDatabase>().MigrateAsync(cancellationToken);
    }
}
