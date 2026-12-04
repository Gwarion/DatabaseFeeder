using System.ComponentModel.DataAnnotations.Schema;

namespace DatabaseFeeder.Tests.Mock;

public sealed class Customer : EntityBase
{
    [Column("DisplayName")]
    public string Name { get; set; } = "";
    public ICollection<Order> Orders { get; set; } = [];
}
