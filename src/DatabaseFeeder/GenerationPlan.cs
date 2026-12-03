namespace DatabaseFeeder;

internal sealed record RunRequest(string Database, List<TableRequest> Tables);
internal sealed record TableRequest(string Entity, long RowCount, ParentRequest? Parent = null);
internal sealed record ParentRequest(string Entity, string ForeignKey, int ChildrenPerParent = 3);
internal sealed record PlannedTable(EntityMetadata Entity, TableRequest Request, long RowCount);

internal static class GenerationPlan
{
    public static IReadOnlyList<PlannedTable> Create(FeederModel model, RunRequest request)
    {
        ValidateRequest(request);
        var pending = request.Tables.ToList();
        var plan = new List<PlannedTable>();
        while (pending.Count > 0)
        {
            var next = pending.FirstOrDefault(table => table.Parent == null || plan.Any(parent => parent.Entity.Id == table.Parent.Entity))
                ?? throw new ArgumentException("Relationships contain a cycle or reference a parent table that is not selected.");
            var entity = model.Entities.SingleOrDefault(entity => entity.Id == next.Entity)
                ?? throw new ArgumentException($"Unknown entity: {next.Entity}.");
            ValidateEntity(model, entity);
            var rowCount = GetRowCount(entity, next, plan);
            if (rowCount < 1)
            {
                throw new ArgumentException($"Row count for {entity.Name} must be positive.");
            }

            plan.Add(new(entity, next, rowCount));
            pending.Remove(next);
        }
        _ = plan.Aggregate(0L, (total, table) => checked(total + table.RowCount));
        return plan;
    }

    private static void ValidateRequest(RunRequest request)
    {
        if (request == null)
        {
            throw new ArgumentException("Provide a generation request.");
        }

        if (string.IsNullOrWhiteSpace(request.Database))
        {
            throw new ArgumentException("Select a database.");
        }

        if (request.Tables is not { Count: > 0 })
        {
            throw new ArgumentException("Select at least one table.");
        }

        if (request.Tables.Any(table => table == null || string.IsNullOrWhiteSpace(table.Entity)))
        {
            throw new ArgumentException("Each table must identify an entity.");
        }

        if (request.Tables.Select(table => table.Entity).Distinct().Count() != request.Tables.Count)
        {
            throw new ArgumentException("Select each entity only once.");
        }
    }

    private static void ValidateEntity(FeederModel model, EntityMetadata entity)
    {
        if (entity.HasUnsupportedMapping || model.Entities.Count(candidate => candidate.Schema == entity.Schema && candidate.Table == entity.Table) != 1)
        {
            throw new ArgumentException($"Shared-table, multi-table, or mapped inheritance is not supported for {entity.Name}. Inherited columns from an unmapped CLR base class are supported.");
        }

        var keys = entity.Properties.Where(property => property.PrimaryKey).ToArray();
        if (keys.Length != 1 || keys[0].Property.ClrType != typeof(Guid))
        {
            throw new ArgumentException($"{entity.Name} requires one GUID primary key.");
        }

        foreach (var property in entity.Properties.Where(property => !property.Generated))
        {
            RandomValueGenerator.Validate(property);
        }
    }

    private static long GetRowCount(EntityMetadata entity, TableRequest request, IReadOnlyList<PlannedTable> plan)
    {
        if (request.Parent is not { } parent)
        {
            return request.RowCount;
        }

        if (parent.ChildrenPerParent < 1)
        {
            throw new ArgumentException("Children per parent must be positive.");
        }

        var foreignKey = entity.Properties.SingleOrDefault(property => property.Name == parent.ForeignKey);
        if (foreignKey == null || foreignKey.Generated || foreignKey.PrimaryKey ||
            (Nullable.GetUnderlyingType(foreignKey.Property.ClrType) ?? foreignKey.Property.ClrType) != typeof(Guid))
        {
            throw new ArgumentException($"{entity.Name}.{parent.ForeignKey} must be a writable GUID property.");
        }

        return checked(plan.Single(table => table.Entity.Id == parent.Entity).RowCount * parent.ChildrenPerParent);
    }
}
