using DatabaseFeeder.Tests.Mock;

namespace DatabaseFeeder.Tests.Fixtures;

internal sealed class BoundedEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public byte[] Payload { get; set; } = [];
    public decimal Amount { get; set; }
    public OrderStatus Status { get; set; }
}
