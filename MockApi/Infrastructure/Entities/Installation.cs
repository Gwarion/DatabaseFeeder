using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

/// <summary>Explicit Computer N-N Software join with a payload. Surrogate key plus two single-column FKs.</summary>
[Table("Installations")]
public class Installation
{
    [Key]
    public Guid Id { get; set; }

    public Guid ComputerId { get; set; }

    public Computer Computer { get; set; } = null!;

    public Guid SoftwareId { get; set; }

    public Software Software { get; set; } = null!;

    public DateTime InstalledAt { get; set; }

    [Required]
    [MaxLength(32)]
    public string Version { get; set; } = "";
}
