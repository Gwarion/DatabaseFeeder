using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests.Fixtures;

internal sealed class BoundedContext(string connectionString = TestModel.MetadataOnlyConnection) : DbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlServer(connectionString);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<BoundedEntity>();
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Name).HasMaxLength(3);
        entity.Property(e => e.Payload).HasMaxLength(5);
        entity.Property(e => e.Amount).HasPrecision(2, 2);
        entity.Property(e => e.Status).HasConversion<byte>();
        entity.Property(e => e.Code).HasColumnType("varchar(10)");
        entity.Property(e => e.Rate).HasColumnType("decimal(5,2)");
        entity.Property(e => e.Active).HasDefaultValue(true);
        entity.Property(e => e.UpdatedAt).HasDefaultValueSql("sysutcdatetime()");
        entity.Property(e => e.Doubled).HasComputedColumnSql("1 * 2");

        // no primary key : the feeder must leave it out
        modelBuilder.Entity<KeylessEntity>().ToTable("Keyless").HasNoKey();
    }
}
