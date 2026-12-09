using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder.Backend.Model;

/// <summary>One table-mapped EF entity : its table and mapped columns</summary>
internal sealed record EntityMetadata(
    string Id,
    string Name,
    string Schema,
    string Table,
    IReadOnlyList<PropertyMetadata> Properties)
{
    public Type ClrType { get; init; }

    public IEnumerable<PropertyMetadata> WritableProperties => Properties.Where(property => !property.IsDatabaseGenerated);

    /// <summary>static factory method to extract the required metadata from the IEntity</summary>
    public static EntityMetadata From(IEntityType entity)
    {
        var table = StoreObjectIdentifier.Table(entity.GetTableName(), entity.GetSchema());

        // skips properties not mapped to a column of this table
        var properties = entity.GetProperties()
            .Where(property => property.GetColumnName(table) is not null)
            .Select(property => PropertyMetadata.From(entity, property, table))
            .ToArray();

        // some shared-type entities have no CLR type of their own : EF name used instead
        return new(
            entity.Name,
            entity.HasSharedClrType ? entity.Name : entity.ClrType.Name,
            entity.GetSchema() ?? "dbo",
            entity.GetTableName(),
            properties)
        {
            ClrType = entity.HasSharedClrType ? null : entity.ClrType
        };
    }
}
