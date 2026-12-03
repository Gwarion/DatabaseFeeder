using System.Text.Json;

namespace DatabaseFeeder;

public sealed record RunRequest(string Database, List<TableRequest> Tables);
public sealed record TableRequest(string Entity, long RowCount, Dictionary<string, JsonElement>? Values = null, ParentRequest? Parent = null);
public sealed record ParentRequest(string Entity, string ForeignKey, int ChildrenPerParent = 3);
public sealed record PlannedTable(EntityMetadata Entity, TableRequest Request, long RowCount);

public static class GenerationPlan
{
    public static IReadOnlyList<PlannedTable> Create(FeederModel model, RunRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Database)) throw new ArgumentException("Select a database.");
        if (request.Tables is not { Count: > 0 }) throw new ArgumentException("Select at least one table.");
        if (request.Tables.Select(t => t.Entity).Distinct().Count() != request.Tables.Count) throw new ArgumentException("Select each entity only once.");
        var pending = request.Tables.ToList();
        var result = new List<PlannedTable>();
        while (pending.Count > 0)
        {
            var next = pending.FirstOrDefault(t => t.Parent == null || result.Any(p => p.Entity.Id == t.Parent.Entity));
            if (next == null) throw new ArgumentException("Relationships contain a cycle or reference a parent table that is not selected.");
            var entity = model.Entities.SingleOrDefault(e => e.Id == next.Entity) ?? throw new ArgumentException($"Unknown entity: {next.Entity}.");
            if (entity.HasUnsupportedMapping || model.Entities.Count(e => e.Schema == entity.Schema && e.Table == entity.Table) != 1)
                throw new ArgumentException($"Shared-table, multi-table, or mapped inheritance is not supported for {entity.Name}. Inherited columns from an unmapped CLR base class are supported.");
            var keys = entity.Properties.Where(p => p.PrimaryKey).ToArray();
            if (keys.Length != 1 || keys[0].Property.ClrType != typeof(Guid)) throw new ArgumentException($"{entity.Name} requires one GUID primary key.");
            var rows = next.RowCount;
            if (next.Parent is { } parent)
            {
                if (parent.ChildrenPerParent < 1) throw new ArgumentException("Children per parent must be positive.");
                var foreignKey = entity.Properties.SingleOrDefault(p => p.Name == parent.ForeignKey);
                if (foreignKey == null || foreignKey.Generated || foreignKey.PrimaryKey || (Nullable.GetUnderlyingType(foreignKey.Property.ClrType) ?? foreignKey.Property.ClrType) != typeof(Guid))
                    throw new ArgumentException($"{entity.Name}.{parent.ForeignKey} must be a writable GUID property.");
                rows = checked(result.Single(p => p.Entity.Id == parent.Entity).RowCount * parent.ChildrenPerParent);
            }
            if (rows < 1) throw new ArgumentException($"Row count for {entity.Name} must be positive.");
            foreach (var (name, value) in next.Values ?? [])
            {
                var property = entity.Properties.SingleOrDefault(p => p.Name == name);
                if (property == null || property.Generated || property.PrimaryKey || next.Parent?.ForeignKey == name)
                    throw new ArgumentException($"{entity.Name}.{name} cannot have a fixed value.");
                RandomValueGenerator.ParseFixed(property, value);
            }
            foreach (var property in entity.Properties.Where(p => !p.Generated)) RandomValueGenerator.Validate(property);
            result.Add(new(entity, next, rows));
            pending.Remove(next);
        }
        _ = result.Aggregate(0L, (total, table) => checked(total + table.RowCount));
        return result;
    }
}
