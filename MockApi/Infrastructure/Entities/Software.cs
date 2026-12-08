using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

[Table("Softwares")]
public class Software
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = "";

    [MaxLength(100)]
    public string? Publisher { get; set; }

    public List<Installation> Installations { get; set; } = [];

    public List<User> LicensedUsers { get; set; } = [];
}
