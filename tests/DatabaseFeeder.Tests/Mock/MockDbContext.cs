using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DatabaseFeeder.Tests.Mock;

public sealed class MockDbContext(DbContextOptions<MockDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Computer> Computers => Set<Computer>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureEntity(modelBuilder.Entity<Customer>(), "Customers");
        ConfigureEntity(modelBuilder.Entity<Order>(), "Orders");
        ConfigureEntity(modelBuilder.Entity<Product>(), "Products");
        ConfigureEntity(modelBuilder.Entity<OrderLine>(), "OrderLines");
        ConfigureEntity(modelBuilder.Entity<User>(), "Users");
        ConfigureEntity(modelBuilder.Entity<Account>(), "Accounts");
        ConfigureEntity(modelBuilder.Entity<Computer>(), "Computers");
        modelBuilder.Entity<User>().Property(x => x.Name).HasMaxLength(120);
        modelBuilder.Entity<Computer>().Property(x => x.Name).HasMaxLength(120);
        modelBuilder.Entity<Customer>().Property(x => x.Name).HasMaxLength(120);
        modelBuilder.Entity<Order>().Property(x => x.Status).HasConversion<byte>();
        modelBuilder.Entity<Order>().Property(x => x.Total).HasPrecision(18, 2);
        modelBuilder.Entity<Customer>().HasOne<Customer>().WithMany().HasForeignKey(x => x.ReferredById);
        modelBuilder.Entity<Customer>().HasOne<Order>().WithMany().HasForeignKey(x => x.FavoriteOrderId);
        modelBuilder.Entity<Order>().HasOne(x => x.Customer).WithMany(x => x.Orders).HasForeignKey(x => x.CustomerId);
        modelBuilder.Entity<Product>().Property(x => x.Name).HasMaxLength(160);
        modelBuilder.Entity<Product>().Property(x => x.Price).HasPrecision(18, 2);
    }

    private static void ConfigureEntity<T>(EntityTypeBuilder<T> builder, string table) where T : EntityBase
    {
        builder.ToTable(table, "sample");
        builder.HasKey(x => x.Guid).IsClustered(false);
        builder.Property(x => x.Guid).ValueGeneratedNever();
        builder.Property(x => x.InternalId).UseIdentityColumn();
        builder.HasIndex(x => x.InternalId).IsUnique().IsClustered();
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
    }
}
