using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

[Table("Users")]
public class User
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string FirstName { get; set; } = "";

    [Required]
    [MaxLength(100)]
    public string LastName { get; set; } = "";

    [MaxLength(256)]
    public string? Email { get; set; }

    public DateOnly HiredOn { get; set; }

    public bool IsActive { get; set; }

    public Guid DepartmentId { get; set; }

    public Department Department { get; set; } = null!;

    /// <summary>Optional self-reference.</summary>
    public Guid? ManagerId { get; set; }

    public User? Manager { get; set; }

    public List<User> Reports { get; set; } = [];

    public UserProfile? Profile { get; set; }

    /// <summary>Licenses: many-to-many through the EF-managed UserSoftwareLicenses join table.</summary>
    public List<Software> LicensedSoftware { get; set; } = [];
}
