using System.Data.Common;
using GiftCardSystem.GiftCards.Application;
using GiftCardSystem.GiftCards.Contracts;
using GiftCardSystem.GiftCards.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace GiftCardSystem.GiftCards.Infrastructure;

public static class GiftCardsModuleRegistration
{
    public static void AddGiftCardsModule(this IServiceCollection services)
    {
        services.AddDbContext<GiftCardsDbContext>((provider, options) =>
            options.UseNpgsql(provider.GetRequiredService<DbConnection>(), postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", "gift_cards")));
        services.AddScoped<IGiftCardIssuances, GiftCardIssuances>();
        services.AddScoped(provider => new GiftCardsDatabase(provider.GetRequiredService<GiftCardsDbContext>()));
    }
}
