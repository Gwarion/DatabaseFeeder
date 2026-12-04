namespace DatabaseFeeder;

internal interface IFeederMetadata
{
    FeederModel GetModel();
    string GetConnectionString();
}
