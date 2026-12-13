using System.Data.Common;
using GiftCardSystem.Loyalty.Application;
using GiftCardSystem.Loyalty.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.Loyalty.Infrastructure;

public static class LoyaltyModule
{
    public static void AddLoyaltyModule(this IServiceCollection services)
    {
        services.AddDbContext<LoyaltyDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", "loyalty")));
        services.AddScoped<ILoyaltyAccounts, LoyaltyAccounts>();
    }

    public static Task MigrateLoyaltyAsync(this IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<LoyaltyDbContext>().Database.MigrateAsync(cancellationToken);

    public static async Task<IDbContextTransaction> EnlistLoyaltyAsync(
        this IServiceProvider services, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var enlistment = await services.GetRequiredService<LoyaltyDbContext>().Database
            .UseTransactionAsync(transaction, cancellationToken);
        return enlistment!;
    }

    public static void ClearLoyaltyTracking(this IServiceProvider services) =>
        services.GetRequiredService<LoyaltyDbContext>().ChangeTracker.Clear();
}
