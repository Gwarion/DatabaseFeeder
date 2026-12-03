using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Text.Json.Serialization;

namespace DatabaseFeeder;

internal sealed record FeederModel(IReadOnlyList<EntityMetadata> Entities, IReadOnlyList<RelationshipMetadata> Relationships);
internal sealed record RelationshipMetadata(string Entity, string ForeignKey, string ParentEntity);
internal sealed record EntityMetadata(string Id, string Name, string Schema, string Table, IReadOnlyList<PropertyMetadata> Properties)
{
    [JsonIgnore] public bool HasUnsupportedMapping { get; init; }
}
internal sealed record PropertyMetadata(string Name, string Column, string Type, bool Nullable, bool Generated, bool PrimaryKey, string[] EnumValues, [property: JsonIgnore] IProperty Property);

internal static class ModelInspector
{
    public static FeederModel Inspect(IModel model)
    {
        var mappedEntities = model.GetEntityTypes().Where(entity => entity.GetTableName() != null).ToArray();
        var entities = mappedEntities.Where(entity => !entity.IsOwned())
            .Select(entity => DescribeEntity(entity, mappedEntities)).ToArray();
        return new(entities, DiscoverRelationships(model, entities));
    }

    private static EntityMetadata DescribeEntity(IEntityType entity, IEntityType[] mappedEntities)
    {
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var properties = entity.GetProperties().Where(property => property.GetColumnName(table) != null)
            .Select(property => DescribeProperty(entity, property, table)).ToArray();
        return new(entity.Name, entity.ClrType.Name, entity.GetSchema() ?? "dbo", entity.GetTableName()!, properties)
        {
            HasUnsupportedMapping = entity.BaseType != null || entity.GetDerivedTypes().Any() ||
                entity.GetMappingFragments(StoreObjectType.Table).Any() ||
                mappedEntities.Count(candidate => candidate.GetTableName() == entity.GetTableName() && candidate.GetSchema() == entity.GetSchema()) > 1
        };
    }

    private static PropertyMetadata DescribeProperty(IEntityType entity, IProperty property, StoreObjectIdentifier table)
    {
        var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
        var primaryKey = entity.FindPrimaryKey()?.Properties.Contains(property) == true;
        var generated = property.GetComputedColumnSql(table) != null ||
            property.IsConcurrencyToken && property.ClrType == typeof(byte[]) ||
            property.ValueGenerated != ValueGenerated.Never && !(primaryKey && type == typeof(Guid));
        return new(property.Name, property.GetColumnName(table)!, type.Name, property.IsNullable, generated, primaryKey,
            type.IsEnum ? Enum.GetNames(type) : [], property);
    }

    private static RelationshipMetadata[] DiscoverRelationships(IModel model, EntityMetadata[] entities)
    {
        var relationships = new List<RelationshipMetadata>();
        foreach (var entity in entities)
        {
            var foreignKeys = model.FindEntityType(entity.Id)!.GetForeignKeys().ToArray();
            foreach (var property in entity.Properties.Where(property => !property.PrimaryKey && !property.Generated))
            {
                var type = Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType;
                if (type != typeof(Guid))
                {
                    continue;
                }

                var foreignKey = foreignKeys.FirstOrDefault(key => key.Properties.Count == 1 && key.Properties[0].Name == property.Name &&
                    key.PrincipalKey == key.PrincipalEntityType.FindPrimaryKey());
                var parents = foreignKey == null
                    ? entities.Where(parent => property.Name.Equals(parent.Name + "Id", StringComparison.OrdinalIgnoreCase))
                    : entities.Where(parent => parent.Id == foreignKey.PrincipalEntityType.Name);
                foreach (var parent in parents)
                {
                    relationships.Add(new(entity.Id, property.Name, parent.Id));
                }
            }
        }
        return relationships.ToArray();
    }
}
