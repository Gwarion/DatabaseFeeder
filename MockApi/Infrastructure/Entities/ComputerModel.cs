using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MockApi.Infrastructure.Entities;

[Table("ComputerModels")]
public class ComputerModel
{
    [Key]
    public Guid Id { get; set; }

    [Required]
    [MaxLength(100)]
    public string Manufacturer { get; set; } = "";

    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = "";

    public ComputerType Type { get; set; }

    public List<Computer> Computers { get; set; } = [];
}
