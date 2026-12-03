namespace DatabaseFeeder;

internal sealed record PlannedTable(EntityMetadata Entity, TableRequest Request, long RowCount);
