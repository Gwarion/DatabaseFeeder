using DatabaseFeeder.Tests.Mock;

namespace DatabaseFeeder.Tests.Fixtures;

internal sealed class BoundedEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public byte[] Payload { get; set; } = [];
    public decimal Amount { get; set; }
    public OrderStatus Status { get; set; }
    public string Code { get; set; } = "";
    public decimal Rate { get; set; }
    public bool Active { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int Doubled { get; set; }
}
