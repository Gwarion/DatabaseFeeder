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

    public IEnumerable<PropertyMetadata> WritableProperties => Properties.Where(property => !property.IsDatabaseGenerated);

    /// <summary>Describes a table-mapped entity and its mapped columns.</summary>
    public static EntityMetadata From(IEntityType entity)
    {
        var table = StoreObjectIdentifier.Table(entity.GetTableName(), entity.GetSchema());

        var properties = entity.GetProperties()
            .Where(property => property.GetColumnName(table) is not null)
            .Select(property => PropertyMetadata.From(entity, property, table))
            .ToArray();

        return new(entity.Name, entity.HasSharedClrType ? entity.Name : entity.ClrType.Name, entity.GetSchema() ?? DefaultSchema, entity.GetTableName(), properties)
        {
            ClrType = entity.HasSharedClrType ? null : entity.ClrType
        };
    }
}
