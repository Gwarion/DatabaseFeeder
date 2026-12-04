namespace DatabaseFeeder.Tests.Mock;

public sealed class OrderLine : EntityBase
{
    public Guid OrderId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
}
