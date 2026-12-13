using GiftCardSystem.Purchasing.Domain;
using Microsoft.EntityFrameworkCore;

namespace GiftCardSystem.Purchasing.Infrastructure.Persistence;

internal sealed class PurchasingDbContext(DbContextOptions<PurchasingDbContext> options) : DbContext(options)
{
    public DbSet<CartRow> Carts => Set<CartRow>();
    public DbSet<CartItemRow> CartItems => Set<CartItemRow>();

    public DbSet<OrderRow> Orders => Set<OrderRow>();

    internal async Task<CartRow?> LockCartAsync(Guid userId, Guid cartId, CancellationToken cancellationToken)
    {
        var matches = await Carts.FromSql($"""
            SELECT * FROM purchasing."Carts"
            WHERE "CartId" = {cartId} AND "UserId" = {userId}
            FOR UPDATE
            """).AsNoTracking().ToListAsync(cancellationToken);
        return matches.SingleOrDefault();
    }

    internal Task<List<CartItem>> ReadCartItemsAsync(Guid cartId, CancellationToken cancellationToken) =>
        CartItems.Where(item => item.CartId == cartId)
            .Select(item => new CartItem(item.ItemId, item.Amount, item.Quantity)).ToListAsync(cancellationToken);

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
        modelBuilder.Entity<OrderRow>(order =>
        {
            order.ToTable("Orders");
            order.HasKey(row => row.OrderId);
            order.Property(row => row.OrderId).ValueGeneratedNever();
            order.Property(row => row.Status).HasConversion<string>();
            order.HasIndex(row => row.UserId);
            order.HasOne<CartRow>().WithMany().HasForeignKey(row => row.CartId).OnDelete(DeleteBehavior.Restrict);
            order.HasMany(row => row.Items).WithOne().HasForeignKey(row => row.OrderId);
        });
        modelBuilder.Entity<OrderItemRow>(item =>
        {
            item.ToTable("OrderItems");
            item.HasKey(row => new { row.OrderId, row.Amount });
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
