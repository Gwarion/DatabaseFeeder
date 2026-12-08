using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

internal sealed record EntityMetadata(
    string Id,
    string Name,
    string Schema,
    string Table,
    IReadOnlyList<PropertyMetadata> Properties)
{
    private const string DefaultSchema = "dbo";

    /// <summary>The entity's CLR type, or null for a shared-type entity (a Dictionary-backed join table).</summary>
    public Type ClrType { get; init; }

    /// <summary>Other entities this one references through an EF foreign key, so their rows must outlive this entity's rows.</summary>
    public IReadOnlyList<ParentReference> Parents { get; init; } = [];

    /// <summary>True when a foreign key points back at this same entity (Users.ManagerId → Users).</summary>
    public bool IsSelfReferencing { get; init; }

    public IEnumerable<PropertyMetadata> WritableProperties => Properties.Where(property => !property.IsDatabaseGenerated);

    /// <summary>Describes a table-mapped entity: its mapped columns and the entities its foreign keys point at.</summary>
    public static EntityMetadata From(IEntityType entity)
    {
        var table = StoreObjectIdentifier.Table(entity.GetTableName(), entity.GetSchema());

        var properties = entity.GetProperties()
            .Where(property => property.GetColumnName(table) is not null)
            .Select(property => PropertyMetadata.From(entity, property, table))
            .ToArray();

        var foreignKeys = entity.GetForeignKeys().ToArray();
        var parents = foreignKeys
            .Where(foreignKey => foreignKey.PrincipalEntityType != entity)
            .GroupBy(foreignKey => foreignKey.PrincipalEntityType.Name)
            .Select(group => new ParentReference(group.Key, group.Any(foreignKey => foreignKey.IsRequired)))
            .ToArray();

        return new(entity.Name, entity.HasSharedClrType ? entity.Name : entity.ClrType.Name, entity.GetSchema() ?? DefaultSchema, entity.GetTableName(), properties)
        {
            ClrType = entity.HasSharedClrType ? null : entity.ClrType,
            Parents = parents,
            IsSelfReferencing = foreignKeys.Any(foreignKey => foreignKey.PrincipalEntityType == entity)
        };
    }
}

/// <param name="IsRequired">False for a nullable foreign key, which only blocks a delete when it actually points at a row.</param>
internal sealed record ParentReference(string EntityId, bool IsRequired);
