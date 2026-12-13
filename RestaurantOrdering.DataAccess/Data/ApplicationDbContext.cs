
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RestaurantOrdering.DataAccess.Models;

namespace RestaurantOrdering.DataAccess.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<StaffToken> StaffTokens => Set<StaffToken>();
    public DbSet<MenuCategory> MenuCategories => Set<MenuCategory>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<RestaurantTable> RestaurantTables => Set<RestaurantTable>();
    public DbSet<TableSession> TableSessions => Set<TableSession>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<StaffToken>(entity =>
        {
            entity.Property(token => token.Id).ValueGeneratedNever();
            entity.HasIndex(token => token.ExpiresAt);
        });

        // Menu categories
        builder.Entity<MenuCategory>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(x => x.Name)
                .IsUnique();
        });

        // Menu items
        builder.Entity<MenuItem>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(x => x.Description)
                .HasMaxLength(1000);

            entity.Property(x => x.Version).IsConcurrencyToken();

            entity.Property(x => x.Price)
                .HasPrecision(12, 2);

            entity.HasOne(x => x.MenuCategory)
                .WithMany(x => x.MenuItems)
                .HasForeignKey(x => x.MenuCategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.MenuCategoryId);
        });

        // Restaurant tables
        builder.Entity<RestaurantTable>(entity =>
        {
            entity.Property(x => x.Name)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(x => x.AccessCode)
                .IsRequired()
                .HasMaxLength(100);

            entity.HasIndex(x => x.Name)
                .IsUnique();

            entity.HasIndex(x => x.AccessCode)
                .IsUnique();
        });

        // Table sessions
        builder.Entity<TableSession>(entity =>
        {
            entity.Property(x => x.WaiterCallReason).HasMaxLength(200);
            entity.HasOne(x => x.RestaurantTable)
                .WithMany(x => x.Sessions)
                .HasForeignKey(x => x.RestaurantTableId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.RestaurantTableId, x.IsOpen });

            entity.HasIndex(x => x.RestaurantTableId)
                .IsUnique()
                .HasFilter("\"IsOpen\" = 1");
        });

        // Orders
        builder.Entity<Order>(entity =>
        {
            entity.Property(x => x.TotalAmount)
                .HasPrecision(12, 2);

            entity.Property(x => x.RejectionReason)
                .HasMaxLength(500);

            entity.HasOne(x => x.TableSession)
                .WithMany(x => x.Orders)
                .HasForeignKey(x => x.TableSessionId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => new { x.TableSessionId, x.RequestId }).IsUnique();
            entity.HasIndex(x => new { x.TableSessionId, x.Status });
            entity.HasIndex(x => x.CreatedAt);
        });

        // Order items
        builder.Entity<OrderItem>(entity =>
        {
            entity.Property(x => x.ItemName)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(x => x.UnitPrice)
                .HasPrecision(12, 2);

            entity.Property(x => x.Note)
                .HasMaxLength(500);

            entity.HasOne(x => x.Order)
                .WithMany(x => x.Items)
                .HasForeignKey(x => x.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.MenuItem)
                .WithMany()
                .HasForeignKey(x => x.MenuItemId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(x => x.OrderId);
        });
    }
}
