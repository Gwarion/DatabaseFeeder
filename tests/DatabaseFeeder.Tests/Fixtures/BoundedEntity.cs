using DatabaseFeeder.Mock;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests;

internal sealed class BoundedEntity
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public byte[] Payload { get; set; } = [];
    public decimal Amount { get; set; }
    public OrderStatus Status { get; set; }
}
