namespace DatabaseFeeder.Tests.Mock;

public sealed class Computer : EntityBase
{
    public Guid UserId { get; set; }
    public Guid AccountId { get; set; }
    public string Name { get; set; } = "";
}
