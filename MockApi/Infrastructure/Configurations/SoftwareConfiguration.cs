using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class SoftwareConfiguration : IEntityTypeConfiguration<Software>
{
    public void Configure(EntityTypeBuilder<Software> builder)
    {
        builder.HasIndex(software => software.Name).HasDatabaseName("IX_Softwares_Name");
    }
}
