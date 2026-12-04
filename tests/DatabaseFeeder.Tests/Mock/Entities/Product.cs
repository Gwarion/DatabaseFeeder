namespace DatabaseFeeder.Tests.Mock;

public sealed class Product : EntityBase
{
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
}
