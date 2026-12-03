using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using System.Text.Json.Serialization;

namespace DatabaseFeeder;

public sealed record FeederModel(IReadOnlyList<EntityMetadata> Entities, IReadOnlyList<RelationshipMetadata> Relationships);
public sealed record RelationshipMetadata(string Entity, string ForeignKey, string ParentEntity);
public sealed record EntityMetadata(string Id, string Name, string Schema, string Table, IReadOnlyList<PropertyMetadata> Properties)
{
    [JsonIgnore] public bool HasUnsupportedMapping { get; init; }
}
public sealed record PropertyMetadata(string Name, string Column, string Type, bool Nullable, bool Generated, bool PrimaryKey, string[] EnumValues)
{
    [JsonIgnore] public IProperty Property { get; init; } = null!;
}

public static class ModelInspector
{
    public static FeederModel Inspect(IModel model)
    {
        var entities = new List<EntityMetadata>();
        foreach (var entity in model.GetEntityTypes().Where(e => e.GetTableName() != null && !e.IsOwned()))
        {
            var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
            var properties = entity.GetProperties().Where(p => p.GetColumnName(table) != null).Select(p =>
            {
                var type = Nullable.GetUnderlyingType(p.ClrType) ?? p.ClrType;
                var key = entity.FindPrimaryKey()?.Properties.Contains(p) == true;
                // GUID keys are generated client-side; other generated columns belong to SQL Server.
                var generated = p.GetComputedColumnSql(table) != null || p.IsConcurrencyToken && p.ClrType == typeof(byte[]) ||
                    p.ValueGenerated != ValueGenerated.Never && !(key && type == typeof(Guid));
                return new PropertyMetadata(p.Name, p.GetColumnName(table)!, type.Name, p.IsNullable, generated, key,
                    type.IsEnum ? Enum.GetNames(type) : []) { Property = p };
            }).ToArray();
            entities.Add(new(entity.Name, entity.ClrType.Name, entity.GetSchema() ?? "dbo", entity.GetTableName()!, properties)
            {
                HasUnsupportedMapping = entity.BaseType != null || entity.GetDerivedTypes().Any() ||
                    entity.GetMappingFragments(StoreObjectType.Table).Any() ||
                    model.GetEntityTypes().Count(e => e.GetTableName() == entity.GetTableName() && e.GetSchema() == entity.GetSchema()) > 1
            });
        }
        var relationships = new List<RelationshipMetadata>();
        foreach (var entity in entities)
        {
            var efEntity = model.FindEntityType(entity.Id)!;
            foreach (var property in entity.Properties.Where(p => !p.PrimaryKey && !p.Generated))
            {
                var fk = efEntity.GetForeignKeys().FirstOrDefault(f => f.Properties.Count == 1 && f.Properties[0].Name == property.Name && f.PrincipalKey == f.PrincipalEntityType.FindPrimaryKey());
                var parent = fk == null
                    ? entities.FirstOrDefault(e => property.Name.Equals(e.Name + "Id", StringComparison.OrdinalIgnoreCase))
                    : entities.FirstOrDefault(e => e.Id == fk.PrincipalEntityType.Name);
                if (parent != null && (Nullable.GetUnderlyingType(property.Property.ClrType) ?? property.Property.ClrType) == typeof(Guid))
                    relationships.Add(new(entity.Id, property.Name, parent.Id));
            }
        }
        return new(entities, relationships);
    }
}
