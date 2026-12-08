using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class ComputerModelConfiguration : IEntityTypeConfiguration<ComputerModel>
{
    public void Configure(EntityTypeBuilder<ComputerModel> builder)
    {
        builder.Property(model => model.Type).HasConversion<byte>();
    }
}
