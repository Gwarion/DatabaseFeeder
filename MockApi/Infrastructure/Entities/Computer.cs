using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

[Table("Computers")]
public class Computer
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(64)]
    public string Hostname { get; set; } = "";

    [MaxLength(64)]
    public string? SerialNumber { get; set; }

    public DateOnly PurchasedOn { get; set; }

    public decimal PurchasePrice { get; set; }

    public Guid ComputerModelId { get; set; }

    public ComputerModel ComputerModel { get; set; } = null!;

    /// <summary>Naming-only reference to Users.Id: no navigation and no FK constraint.</summary>
    public Guid? UserId { get; set; }

    public List<Installation> Installations { get; set; } = [];
}
