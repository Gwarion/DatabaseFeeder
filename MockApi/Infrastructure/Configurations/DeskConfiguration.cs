using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class DeskConfiguration : IEntityTypeConfiguration<Desk>
{
    public void Configure(EntityTypeBuilder<Desk> builder)
    {
        // Naming-only: Desks.UserId and Desks.ComputerId have no navigation and no FK constraint.
        builder.HasIndex(desk => desk.UserId).HasDatabaseName("IX_Desks_UserId");
        builder.HasIndex(desk => desk.ComputerId).HasDatabaseName("IX_Desks_ComputerId");
    }
}
