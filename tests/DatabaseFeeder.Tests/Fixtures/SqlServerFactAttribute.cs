namespace DatabaseFeeder.Tests.Fixtures;

public sealed class SqlServerFactAttribute : FactAttribute
{
    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FEEDER_TEST_CONNECTION_STRING")))
        {
            Skip = "Set FEEDER_TEST_CONNECTION_STRING to a SQL Server connection with CREATE DATABASE permission.";
        }
    }
}
