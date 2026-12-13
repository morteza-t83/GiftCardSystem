using System.Data.Common;
using GiftCardSystem.Payments.Application;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Payments.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace GiftCardSystem.Payments.Infrastructure;

public static class PaymentsModuleRegistration
{
    public static void AddPaymentsModule(this IServiceCollection services)
    {
        services.AddDbContext<PaymentsDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", "payments")));
        services.AddScoped<IPaymentAttempts, PaymentAttempts>();
        services.AddScoped(provider => new PaymentsDatabase(provider.GetRequiredService<PaymentsDbContext>()));
        services.AddSingleton<IPaymentSimulator>(provider =>
            new PostgresPaymentSimulator(provider.GetRequiredService<NpgsqlDataSource>()));
    }
}
