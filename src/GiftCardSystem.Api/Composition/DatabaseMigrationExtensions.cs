using GiftCardSystem.GiftCards.Infrastructure.Persistence;
using GiftCardSystem.Identity.Infrastructure.Persistence;
using GiftCardSystem.Loyalty.Infrastructure.Persistence;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using GiftCardSystem.Payments.Infrastructure.Persistence;

namespace GiftCardSystem.Api.Composition;

internal static class DatabaseMigrationExtensions
{
    public static async Task ApplyModuleMigrationsAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var cancellationToken = app.Lifetime.ApplicationStopping;
        await scope.ServiceProvider.GetRequiredService<IdentityDatabase>().MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<LoyaltyDatabase>().MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<PurchasingDatabase>().MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<PaymentsDatabase>().MigrateAsync(cancellationToken);
        await scope.ServiceProvider.GetRequiredService<GiftCardsDatabase>().MigrateAsync(cancellationToken);
    }
}
