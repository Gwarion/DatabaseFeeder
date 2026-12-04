using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests.Fixtures;

internal sealed class BoundedContext : DbContext
{
    protected override void OnConfiguring(DbContextOptionsBuilder options) =>
        options.UseSqlServer(TestModel.MetadataOnlyConnection);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<BoundedEntity>();
        entity.HasKey(e => e.Id);
        entity.Property(e => e.Name).HasMaxLength(3);
        entity.Property(e => e.Payload).HasMaxLength(5);
        entity.Property(e => e.Amount).HasPrecision(2, 2);
        entity.Property(e => e.Status).HasConversion<byte>();
    }
}
