using DatabaseFeeder.Tests.Mock;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace DatabaseFeeder.Tests.Fixtures;

/// <summary>Creates a uniquely named database for one test and drops it afterwards, so no existing database is touched.</summary>
internal sealed class SqlTestDatabase : IAsyncDisposable
{
    private bool created;

    public SqlTestDatabase()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("FEEDER_TEST_CONNECTION_STRING")!)
        {
            InitialCatalog = "DatabaseFeederTests_" + Guid.NewGuid().ToString("N")
        };
        ConnectionString = connection.ConnectionString;
        Name = connection.InitialCatalog;
        Context = new MockDbContext(new DbContextOptionsBuilder<MockDbContext>().UseSqlServer(ConnectionString).Options);
    }

    public MockDbContext Context { get; }
    public string ConnectionString { get; }
    public string Name { get; }

    public async Task InitializeAsync() => Assert.True(created = await Context.Database.EnsureCreatedAsync());

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (created)
                await Context.Database.EnsureDeletedAsync();
        }
        finally
        {
            await Context.DisposeAsync();
        }
    }
}
