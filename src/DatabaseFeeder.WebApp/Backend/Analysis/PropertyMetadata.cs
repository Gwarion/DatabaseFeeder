using Microsoft.EntityFrameworkCore.Metadata;

namespace DatabaseFeeder;

internal sealed record PropertyMetadata(string Name, string Column, string Type, bool Nullable, bool Generated, bool PrimaryKey, string[] EnumValues, IProperty Property);
