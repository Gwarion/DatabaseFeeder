using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class InstallationConfiguration : IEntityTypeConfiguration<Installation>
{
    public void Configure(EntityTypeBuilder<Installation> builder)
    {
        builder.Property(installation => installation.InstalledAt).HasColumnType("datetime2(0)");

        builder.HasOne(installation => installation.Computer)
            .WithMany(computer => computer.Installations)
            .HasForeignKey(installation => installation.ComputerId)
            .HasConstraintName("FK_Installations_Computers_ComputerId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(installation => installation.Software)
            .WithMany(software => software.Installations)
            .HasForeignKey(installation => installation.SoftwareId)
            .HasConstraintName("FK_Installations_Softwares_SoftwareId")
            .OnDelete(DeleteBehavior.Cascade);
    }
}
