using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure.Configurations;

public class UserProfileConfiguration : IEntityTypeConfiguration<UserProfile>
{
    public void Configure(EntityTypeBuilder<UserProfile> builder)
    {
        // Shared primary key: UserProfiles.UserId is both the PK and the FK to Users.Id.
        builder.HasOne(profile => profile.User)
            .WithOne(user => user.Profile)
            .HasForeignKey<UserProfile>(profile => profile.UserId)
            .HasConstraintName("FK_UserProfiles_Users_UserId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(profile => profile.UserId).ValueGeneratedNever();
    }
}
