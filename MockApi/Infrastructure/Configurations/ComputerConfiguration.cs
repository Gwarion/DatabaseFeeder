using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class ComputerConfiguration : IEntityTypeConfiguration<Computer>
{
    public void Configure(EntityTypeBuilder<Computer> builder)
    {
        builder.Property(computer => computer.PurchasePrice).HasPrecision(10, 2);

        builder.HasOne(computer => computer.ComputerModel)
            .WithMany(model => model.Computers)
            .HasForeignKey(computer => computer.ComputerModelId)
            .HasConstraintName("FK_Computers_ComputerModels_ComputerModelId")
            .OnDelete(DeleteBehavior.NoAction);

        // Naming-only: Computers.UserId suggests Users.Id but has no navigation and no FK constraint.
        builder.HasIndex(computer => computer.UserId).HasDatabaseName("IX_Computers_UserId");
    }
}
