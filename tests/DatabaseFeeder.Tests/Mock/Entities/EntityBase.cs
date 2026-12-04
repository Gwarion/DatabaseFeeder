using System.ComponentModel.DataAnnotations.Schema;

namespace DatabaseFeeder.Tests.Mock;

public abstract class EntityBase
{
    [Column("GUID")]
    public Guid Guid { get; set; }
    public int InternalId { get; set; }
    public DateTime CreatedAt { get; set; }
}
