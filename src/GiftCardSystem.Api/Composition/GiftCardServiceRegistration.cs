using System.Data.Common;
using GiftCardSystem.Api.Application.Carts;
using GiftCardSystem.Api.Application.Notifications;
using GiftCardSystem.Api.Application.Registration;
using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Api.Infrastructure.Notifications;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Catalog.Infrastructure;
using GiftCardSystem.Identity.Infrastructure;
using GiftCardSystem.Loyalty.Infrastructure;
using GiftCardSystem.Purchasing.Infrastructure;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Npgsql;

namespace GiftCardSystem.Api.Composition;

internal static class GiftCardServiceRegistration
{
    public static void AddGiftCardSystem(this IServiceCollection services)
    {
        services.AddScoped<DbConnection>(provider => new NpgsqlConnection(
            provider.GetRequiredService<IConfiguration>().GetConnectionString("GiftCards")
            ?? throw new InvalidOperationException("Set the GiftCards connection string.")));
        services.AddIdentityModule();
        services.AddLoyaltyModule();
        services.AddCatalogModule();
        services.AddPurchasingModule();

        services.AddScoped<RegistrationTransaction>();
        services.AddScoped<RegisterUser>();
        services.AddScoped<AddCartItem>();
        services.AddScoped<QuoteCart>();
        services.AddScoped<NotifyOrderReady>();
        services.AddSingleton<IOrderReadinessNotifier, DevelopmentOrderReadinessNotifier>();

        services.AddSingleton(TimeProvider.System);
        services.AddAuthentication(AccessTokens.Scheme).AddBearerToken();
        services.AddOptions<BearerTokenOptions>(AccessTokens.Scheme)
            .Configure<TimeProvider>((options, clock) =>
            {
                options.TimeProvider = clock;
                options.BearerTokenExpiration = TimeSpan.FromHours(1);
            });
        services.AddSingleton<AccessTokens>();
        services.AddAuthorization();
        services.AddApiDocumentation();
    }
}
