namespace DatabaseFeeder.WebApp.Models;

internal sealed record PropertyResponse(string Name, string Column, string Type, bool Nullable, bool Generated, bool PrimaryKey, string[] EnumValues)
{
    public static PropertyResponse FromMetadata(PropertyMetadata property) =>
        new(property.Name, property.Column, property.Type, property.Nullable, property.Generated, property.PrimaryKey, property.EnumValues);
}
