using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.HasOne(user => user.Department)
            .WithMany(department => department.Users)
            .HasForeignKey(user => user.DepartmentId)
            .HasConstraintName("FK_Users_Departments_DepartmentId")
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(user => user.Manager)
            .WithMany(manager => manager.Reports)
            .HasForeignKey(user => user.ManagerId)
            .HasConstraintName("FK_Users_Users_ManagerId")
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasIndex(user => user.Email).HasDatabaseName("IX_Users_Email");

        // Implicit many-to-many (licenses). No CLR join class; the join table keeps
        // a surrogate Id so that every key and FK stays single-column.
        builder.HasMany(user => user.LicensedSoftware)
            .WithMany(software => software.LicensedUsers)
            .UsingEntity<Dictionary<string, object>>(
                "UserSoftwareLicense",
                license => license.HasOne<Software>().WithMany()
                    .HasForeignKey("SoftwareId")
                    .HasConstraintName("FK_UserSoftwareLicenses_Softwares_SoftwareId")
                    .OnDelete(DeleteBehavior.Cascade),
                license => license.HasOne<User>().WithMany()
                    .HasForeignKey("UserId")
                    .HasConstraintName("FK_UserSoftwareLicenses_Users_UserId")
                    .OnDelete(DeleteBehavior.Cascade),
                license =>
                {
                    license.ToTable("UserSoftwareLicenses");
                    license.Property<Guid>("Id");
                    license.HasKey("Id");
                });
    }
}
