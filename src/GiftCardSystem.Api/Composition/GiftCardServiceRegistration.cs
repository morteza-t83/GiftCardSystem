using System.Data.Common;
using System.Text.Json.Serialization;
using GiftCardSystem.Api.Application.Carts;
using GiftCardSystem.Api.Application.Checkout;
using GiftCardSystem.Api.Application.Orders;
using GiftCardSystem.Api.Application.Payments;
using GiftCardSystem.Api.Application.Notifications;
using GiftCardSystem.Api.Application.Registration;
using GiftCardSystem.Api.Infrastructure.Authentication;
using GiftCardSystem.Api.Infrastructure.Notifications;
using GiftCardSystem.Api.Infrastructure.Transactions;
using GiftCardSystem.Catalog.Infrastructure;
using GiftCardSystem.Identity.Infrastructure;
using GiftCardSystem.Loyalty.Infrastructure;
using GiftCardSystem.Payments.Contracts;
using GiftCardSystem.Purchasing.Contracts;
using GiftCardSystem.Purchasing.Infrastructure;
using GiftCardSystem.Payments.Infrastructure;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Npgsql;

namespace GiftCardSystem.Api.Composition;

internal static class GiftCardServiceRegistration
{
    public static void AddGiftCardSystem(this IServiceCollection services)
    {
        services.AddSingleton(provider => NpgsqlDataSource.Create(
            provider.GetRequiredService<IConfiguration>().GetConnectionString("GiftCards")
            ?? throw new InvalidOperationException("Set the GiftCards connection string.")));
        services.AddScoped<DbConnection>(provider => provider.GetRequiredService<NpgsqlDataSource>().CreateConnection());
        services.AddIdentityModule();
        services.AddLoyaltyModule();
        services.AddCatalogModule();
        services.AddPurchasingModule();
        services.AddPaymentsModule();

        services.AddScoped<PurchaseTransaction>();
        services.AddScoped<StartCheckout>();
        services.AddScoped<TrackOrders>();
        services.AddScoped<RecoverPaymentStart>();
        services.AddScoped<ReconcilePaymentAttempt>();
        services.AddScoped<SelectPaymentOutcome>();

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
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<OrderStatus>(allowIntegerValues: false));
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<PaymentStatus>(allowIntegerValues: false));
        });
        services.AddApiDocumentation();
    }
}
