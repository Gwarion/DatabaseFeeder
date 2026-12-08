using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

/// <summary>Strict 1-0..1 with User: the primary key is also the foreign key to Users.Id.</summary>
[Table("UserProfiles")]
public class UserProfile
{
    [Key]
    public Guid UserId { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [MaxLength(100)]
    public string? Office { get; set; }

    [MaxLength(500)]
    public string? Bio { get; set; }

    public User User { get; set; } = null!;
}
