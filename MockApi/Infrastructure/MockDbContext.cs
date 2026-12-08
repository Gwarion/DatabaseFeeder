using Microsoft.EntityFrameworkCore;
using MockApi.Infrastructure.Entities;

namespace MockApi.Infrastructure;

/// <summary>
/// IT-asset model used to exercise DatabaseFeeder. The schema is created by init.sql, not by migrations.
/// </summary>
public class MockDbContext(DbContextOptions<MockDbContext> options) : DbContext(options)
{
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<ComputerModel> ComputerModels => Set<ComputerModel>();
    public DbSet<Computer> Computers => Set<Computer>();
    public DbSet<Software> Softwares => Set<Software>();
    public DbSet<Installation> Installations => Set<Installation>();
    public DbSet<Desk> Desks => Set<Desk>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("dbo");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MockDbContext).Assembly);
    }
}
