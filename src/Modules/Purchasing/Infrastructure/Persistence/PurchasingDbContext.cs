using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

internal sealed class PurchasingDbContext(DbContextOptions<PurchasingDbContext> options) : DbContext(options)
{
    public DbSet<CartRow> Carts => Set<CartRow>();
    public DbSet<CartItemRow> CartItems => Set<CartItemRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("purchasing");
        modelBuilder.Entity<CartRow>(cart =>
        {
            cart.ToTable("Carts");
            cart.HasKey(value => value.CartId);
            cart.Property(value => value.CartId).ValueGeneratedNever();
            cart.HasIndex(value => value.UserId);
            cart.HasMany(value => value.Items).WithOne().HasForeignKey(value => value.CartId);
        });
        modelBuilder.Entity<CartItemRow>(item =>
        {
            item.ToTable("CartItems");
            item.HasKey(value => value.ItemId);
            item.Property(value => value.ItemId).ValueGeneratedNever();
            item.HasIndex(value => new { value.CartId, value.Amount }).IsUnique();
        });
    }
}
