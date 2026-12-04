namespace DatabaseFeeder;

internal static class GenerationPlan
{
    public static IReadOnlyList<PlannedTable> Create(FeederModel model, RunRequest request, Guid? runId = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateRequest(request);
        var relationships = request.Relationships ?? [];
        ValidateRelationships(model, relationships);
        var selected = request.Tables.Select(table => table.Entity).ToHashSet(StringComparer.Ordinal);
        var active = relationships.Where(relation => selected.Contains(relation.Entity) && selected.Contains(relation.ParentEntity)).ToArray();
        var seed = runId ?? Guid.NewGuid();
        var pending = request.Tables.ToList();
        var plan = new List<PlannedTable>();
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = pending.FirstOrDefault(table => active.Where(relation => relation.Entity == table.Entity)
                .All(relation => plan.Any(parent => parent.Entity.Id == relation.ParentEntity)))
                ?? throw new ArgumentException("Relationships contain a cycle.");
            var entity = model.Entities.SingleOrDefault(entity => entity.Id == next.Entity)
                ?? throw new ArgumentException($"Unknown entity: {next.Entity}.");
            ValidateEntity(model, entity);
            var incoming = active.Where(relation => relation.Entity == entity.Id).ToArray();
            var quantity = incoming.Where(relation => relation.ControlsQuantity).ToArray();
            if (quantity.Length > 1)
            {
                throw new ArgumentException($"{entity.Name} cannot have more than one active relationship controlling quantity.");
            }
            var parent = quantity.Length == 0 ? null : plan.Single(table => table.Entity.Id == quantity[0].ParentEntity);
            var rows = parent == null ? null : new ChildRowMap(parent.RowCount, quantity[0].MinChildren, quantity[0].MaxChildren, seed, entity.Id, cancellationToken);
            if (parent == null && next.RowCount < 1)
            {
                throw new ArgumentException($"Row count for {entity.Name} must be positive.");
            }
            var table = new PlannedTable(entity, next, rows?.RowCount ?? next.RowCount)
            {
                QuantityParent = parent,
                ParentRows = rows
            };
            table = table with { Relationships = incoming.Select(relation => PlanRelationship(table, relation, plan)).ToArray() };
            plan.Add(table);
            pending.Remove(next);
        }
        _ = plan.Aggregate(0L, (total, table) => checked(total + table.RowCount));
        return plan;
    }

    private static PlannedRelationship PlanRelationship(PlannedTable table, RelationshipRequest relationship, IReadOnlyList<PlannedTable> plan)
    {
        var path = new List<ChildRowMap>();
        var current = table;
        while (current.QuantityParent != null)
        {
            path.Add(current.ParentRows!);
            current = current.QuantityParent;
            if (current.Entity.Id == relationship.ParentEntity)
            {
                if (relationship.ReferenceMode == "random")
                {
                    throw new ArgumentException($"{table.Entity.Name}.{relationship.ForeignKey} references a quantity ancestor. Use ancestor mode to preserve ownership.");
                }
                return new(relationship.ForeignKey, relationship.ParentEntity, path);
            }
        }
        if (relationship.ReferenceMode == "random")
        {
            var parent = plan.Single(parent => parent.Entity.Id == relationship.ParentEntity);
            if (table.RowCount > 0 && parent.RowCount == 0)
            {
                throw new ArgumentException($"{table.Entity.Name}.{relationship.ForeignKey} cannot reference {parent.Entity.Name}: no parent rows will be generated.");
            }
            return new(relationship.ForeignKey, relationship.ParentEntity, [], parent.RowCount);
        }
        throw new ArgumentException($"{table.Entity.Name}.{relationship.ForeignKey} must reference a parent in its quantity ancestry.");
    }

    private static void ValidateRequest(RunRequest request)
    {
        if (request == null) throw new ArgumentException("Provide a generation request.");
        if (string.IsNullOrWhiteSpace(request.Database)) throw new ArgumentException("Select a database.");
        if (request.Tables is not { Count: > 0 }) throw new ArgumentException("Select at least one table.");
        if (request.Tables.Any(table => table == null || string.IsNullOrWhiteSpace(table.Entity)))
            throw new ArgumentException("Each table must identify an entity.");
        if (request.Tables.Select(table => table.Entity).Distinct().Count() != request.Tables.Count)
            throw new ArgumentException("Select each entity only once.");
    }

    private static void ValidateRelationships(FeederModel model, IReadOnlyList<RelationshipRequest> relationships)
    {
        var mappings = new HashSet<(string Entity, string ForeignKey)>();
        foreach (var relationship in relationships)
        {
            if (relationship == null) throw new ArgumentException("Each relationship must identify its entities and foreign key.");
            if (relationship.ReferenceMode is not ("ancestor" or "random"))
                throw new ArgumentException("Reference mode must be ancestor or random.");
            if (relationship.ControlsQuantity && relationship.ReferenceMode != "ancestor")
                throw new ArgumentException("Quantity relationships must use ancestor mode.");
            var child = model.Entities.SingleOrDefault(entity => entity.Id == relationship.Entity)
                ?? throw new ArgumentException($"Unknown relationship entity: {relationship.Entity}.");
            var parent = model.Entities.SingleOrDefault(entity => entity.Id == relationship.ParentEntity)
                ?? throw new ArgumentException($"Unknown relationship parent: {relationship.ParentEntity}.");
            if (!mappings.Add((relationship.Entity, relationship.ForeignKey)))
                throw new ArgumentException($"Duplicate relationship for {child.Name}.{relationship.ForeignKey}.");
            if (relationship.MinChildren < 0 || relationship.MaxChildren < relationship.MinChildren)
                throw new ArgumentException("Children per parent must have a nonnegative minimum and a maximum at least as large.");
            var foreignKey = child.Properties.SingleOrDefault(property => property.Name == relationship.ForeignKey);
            if (foreignKey == null || foreignKey.Generated || foreignKey.PrimaryKey ||
                (Nullable.GetUnderlyingType(foreignKey.Property.ClrType) ?? foreignKey.Property.ClrType) != typeof(Guid))
                throw new ArgumentException($"{child.Name}.{relationship.ForeignKey} must be a writable GUID property.");
            var keys = parent.Properties.Where(property => property.PrimaryKey).ToArray();
            if (keys.Length != 1 || keys[0].Property.ClrType != typeof(Guid))
                throw new ArgumentException($"{parent.Name} requires one GUID primary key.");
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

}
