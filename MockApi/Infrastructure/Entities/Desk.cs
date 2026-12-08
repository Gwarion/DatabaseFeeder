using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

/// <summary>
/// UserId and ComputerId are naming-only references: no navigation and no FK constraint.
/// The rule that the desk's computer belongs to the desk's user is not enforced by the database.
/// </summary>
[Table("Desks")]
public class Desk
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string Label { get; set; } = "";

    [MaxLength(50)]
    public string? Building { get; set; }

    public int Floor { get; set; }

    public Guid? UserId { get; set; }

    public Guid? ComputerId { get; set; }
}
