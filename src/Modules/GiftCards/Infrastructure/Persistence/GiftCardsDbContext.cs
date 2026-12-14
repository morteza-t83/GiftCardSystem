using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.GiftCards.Infrastructure.Persistence;

internal sealed class GiftCardsDbContext(DbContextOptions<GiftCardsDbContext> options) : DbContext(options)
{
    internal const string CardCodeConstraint = "PK_GiftCards";
    internal const string IssuanceOrderConstraint = "PK_Issuances";

    public DbSet<GiftCardIssuanceRow> Issuances => Set<GiftCardIssuanceRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("gift_cards");
        modelBuilder.Entity<GiftCardIssuanceRow>(issuance =>
        {
            issuance.ToTable("Issuances");
            issuance.HasKey(row => row.OrderId);
            issuance.Property(row => row.OrderId).ValueGeneratedNever();
            issuance.HasMany(row => row.Cards).WithOne().HasForeignKey(row => row.OrderId);
        });
        modelBuilder.Entity<GiftCardRow>(card =>
        {
            card.ToTable("GiftCards");
            card.HasKey(row => row.Code).HasName(CardCodeConstraint);
            card.Property(row => row.Code).ValueGeneratedNever();
        });
    }
}
