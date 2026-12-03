namespace DatabaseFeeder;

public interface IFeederMetadata
{
    FeederModel GetModel();
    string GetConnectionString();
}
