using DatabaseFeeder.Backend.Enums;

namespace DatabaseFeeder.Backend.Generation.Requests;

internal sealed record RunRequest(
    string Database,
    List<TableRequest> Tables,
    List<RelationshipRequest> Relationships,
    bool EmptyTablesFirst = false,
    RunMode Mode = RunMode.Generate);
