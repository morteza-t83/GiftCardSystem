using System.Data.Common;
using GiftCardSystem.Identity.Application;
using GiftCardSystem.Identity.Contracts;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.Identity.Infrastructure;

public static class IdentityModule
{
    public static void AddIdentityModule(this IServiceCollection services)
    {
        services.AddDbContext<IdentityDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", "identity")));
        services.AddIdentityCore<User>().AddEntityFrameworkStores<IdentityDbContext>();
        services.AddScoped<IUserAccounts, UserAccounts>();
    }

    public static Task MigrateIdentityAsync(this IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<IdentityDbContext>().Database.MigrateAsync(cancellationToken);

    public static async Task<IDbContextTransaction> EnlistIdentityAsync(
        this IServiceProvider services, DbTransaction transaction, CancellationToken cancellationToken)
    {
        var enlistment = await services.GetRequiredService<IdentityDbContext>().Database
            .UseTransactionAsync(transaction, cancellationToken);
        return enlistment!;
    }

    public static void ClearIdentityTracking(this IServiceProvider services) =>
        services.GetRequiredService<IdentityDbContext>().ChangeTracker.Clear();
}
