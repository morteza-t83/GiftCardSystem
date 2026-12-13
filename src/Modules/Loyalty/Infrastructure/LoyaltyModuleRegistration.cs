using System.Data.Common;
using GiftCardSystem.Loyalty.Application;
using GiftCardSystem.Loyalty.Contracts;
using GiftCardSystem.Loyalty.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.Loyalty.Infrastructure;

public static class LoyaltyModuleRegistration
{
    public static void AddLoyaltyModule(this IServiceCollection services)
    {
        services.AddDbContext<LoyaltyDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", "loyalty")));
        services.AddScoped<ILoyaltyAccounts, LoyaltyAccounts>();
        services.AddScoped(provider => new LoyaltyDatabase(provider.GetRequiredService<LoyaltyDbContext>()));
    }
}
