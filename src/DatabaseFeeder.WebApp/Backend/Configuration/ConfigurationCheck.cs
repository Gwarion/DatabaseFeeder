using Microsoft.Extensions.Hosting;

namespace DatabaseFeeder;

internal sealed class ConfigurationCheck(IFeederMetadata metadata) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            metadata.GetConnectionString();
            metadata.GetModel();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("DatabaseFeeder configuration failed. Register a SQL Server DbContext and provide its connection string in JSON configuration. " + ex.Message, ex);
        }
        return Task.CompletedTask;
    }
    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
