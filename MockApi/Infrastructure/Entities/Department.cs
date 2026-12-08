using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

[Table("Departments")]
public class Department
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    [MaxLength(20)]
    public string? CostCenter { get; set; }

    /// <summary>Optional circular reference back to Users (declared FK, added after Users exists).</summary>
    public Guid? HeadUserId { get; set; }

    public User? HeadUser { get; set; }

    public List<User> Users { get; set; } = [];
}
