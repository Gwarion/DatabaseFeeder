using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        // Circular reference: Departments.HeadUserId -> Users.Id while Users.DepartmentId -> Departments.Id.
        builder.HasOne(department => department.HeadUser)
            .WithMany()
            .HasForeignKey(department => department.HeadUserId)
            .HasConstraintName("FK_Departments_Users_HeadUserId")
            .OnDelete(DeleteBehavior.NoAction);
    }
}
