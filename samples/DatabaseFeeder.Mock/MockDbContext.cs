using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace DatabaseFeeder.Mock;

public abstract class EntityBase
{
    [Column("GUID")] public Guid Guid { get; set; }
    public int InternalId { get; set; }
    public DateTime CreatedAt { get; set; }
}
public sealed class Customer : EntityBase
{
    [Column("DisplayName")] public string Name { get; set; } = "";
    public ICollection<Order> Orders { get; set; } = [];
}
public enum OrderStatus { Pending = 1, Processing = 2, Complete = 3 }
public sealed class Order : EntityBase
{
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public OrderStatus Status { get; set; }
    public decimal Total { get; set; }
}
public sealed class Product : EntityBase
{
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
}
public sealed class OrderLine : EntityBase
{
    // Scalar-only relationships deliberately exercise naming suggestions.
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}
public sealed class MockDbContext(DbContextOptions<MockDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        Configure(modelBuilder.Entity<Customer>(), "Customers");
        Configure(modelBuilder.Entity<Order>(), "Orders");
        Configure(modelBuilder.Entity<Product>(), "Products");
        Configure(modelBuilder.Entity<OrderLine>(), "OrderLines");
        modelBuilder.Entity<Customer>().Property(x => x.Name).HasMaxLength(120);
        modelBuilder.Entity<Order>().Property(x => x.Status).HasConversion<byte>();
        modelBuilder.Entity<Order>().Property(x => x.Total).HasPrecision(18, 2);
        modelBuilder.Entity<Order>().HasOne(x => x.Customer).WithMany(x => x.Orders).HasForeignKey(x => x.CustomerId);
        modelBuilder.Entity<Product>().Property(x => x.Name).HasMaxLength(160);
        modelBuilder.Entity<Product>().Property(x => x.Price).HasPrecision(18, 2);
    }
    private static void Configure<T>(EntityTypeBuilder<T> builder, string table) where T : EntityBase
    {
        builder.ToTable(table, "sample");
        builder.HasKey(x => x.Guid).IsClustered(false);
        builder.Property(x => x.Guid).ValueGeneratedNever();
        builder.Property(x => x.InternalId).UseIdentityColumn();
        builder.HasIndex(x => x.InternalId).IsUnique().IsClustered();
        builder.Property(x => x.CreatedAt).HasColumnType("datetime2");
    }
}

