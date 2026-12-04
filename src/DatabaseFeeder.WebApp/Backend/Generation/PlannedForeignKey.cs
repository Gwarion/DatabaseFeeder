namespace DatabaseFeeder.WebApp.Backend.Generation;

/// <summary>ParentKeys[row] is the value of the foreign key <see cref="Property"/> for that row.</summary>
internal sealed record PlannedForeignKey(string Property, Guid[] ParentKeys);
