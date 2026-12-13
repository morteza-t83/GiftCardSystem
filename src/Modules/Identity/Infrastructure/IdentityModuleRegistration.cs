using System.Data.Common;
using GiftCardSystem.Identity.Application;
using GiftCardSystem.Identity.Contracts;
using GiftCardSystem.Identity.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.Identity.Infrastructure;

public static class IdentityModuleRegistration
{
    public static void AddIdentityModule(this IServiceCollection services)
    {
        services.AddDbContext<IdentityDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", "identity")));
        services.AddIdentityCore<IdentityUserEntity>().AddEntityFrameworkStores<IdentityDbContext>();
        services.AddScoped<IUserAccounts, UserAccounts>();
        services.AddScoped(provider => new IdentityDatabase(provider.GetRequiredService<IdentityDbContext>()));
    }
}
