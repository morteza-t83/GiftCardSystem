using System.Data.Common;
using GiftCardSystem.Purchasing.Application;
using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.Purchasing.Infrastructure;

public static class PurchasingModuleRegistration
{
    public static void AddPurchasingModule(this IServiceCollection services)
    {
        services.AddDbContext<PurchasingDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", "purchasing")));
        services.AddScoped<ICarts, Carts>();
        services.AddScoped<IOrders, Orders>();
        services.AddScoped(provider => new PurchasingDatabase(provider.GetRequiredService<PurchasingDbContext>()));
    }
}
