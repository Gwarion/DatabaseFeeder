namespace DatabaseFeeder.Tests.Mock;

public sealed class Order : EntityBase
{
    public Guid CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public OrderStatus Status { get; set; }
    public decimal Total { get; set; }
}
