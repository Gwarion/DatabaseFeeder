# DatabaseFeeder

Local SQL Server data generation from your registered EF Core model. .NET 10 / EF Core 10.

## Run

```powershell
docker compose -f dev/compose.yaml up --build -d
```

Open [localhost:5232](http://localhost:5232). The WebApp creates its demonstration database when sample initialization is enabled. The reusable feeder only writes to existing schemas and tables.

For Kestrel with SQL Server in Docker:

```powershell
docker compose -f dev/compose.yaml up -d sql
dotnet run --project src/DatabaseFeeder.WebApp -- --Sample:InitializeDatabase=true
```

Initialization is optional after the first start. SQL listens on `127.0.0.1,14333`. Sample credentials are in appsettings.json and Compose; `FEEDER_SQL_PASSWORD` overrides the Compose password. Match that value in the local host configuration when running Kestrel.

`docker compose -f dev/compose.yaml down` stops the stack and preserves data. Adding `--volumes` deletes sample data. Both ports bind to loopback; the app is an unauthenticated local developer tool.

## Integrate

Use `src/DatabaseFeeder.WebApp` as the local host. Replace its Mock project reference with your model assembly and replace the `MockDbContext` registration in `Program.cs` with your context. Remove the sample initialization block and `Initialization/SampleDatabase.cs` when using your own model.

The host references `src/DatabaseFeeder/DatabaseFeeder.csproj` for database analysis and generation. Its startup is:

```csharp
using DatabaseFeeder;
using DatabaseFeeder.WebApp.Endpoints;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Database.");

builder.Services.AddDbContextPool<YourContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseFeeder<YourContext>();

var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapDatabaseFeeder();
app.Run();
```

Keep your existing context registration, including any DI dependencies. Configure the connection string in JSON. The context supplies the finalized model; the feeder uses separate SQL connections with the selected database as `Initial Catalog`. Pooled context connections are never changed. Missing configuration produces an explicit startup error. The UI occupies `/`, the API `/api/feeder`.

## Use

1. Select an accessible writable database.
2. Search tables and select those to populate. Filter to selected tables to review the plan.
3. Set row counts or choose a parent and its child GUID property. Default: three children per parent; child counts are derived.
4. Generate and monitor the run. Cancellation retains completed inserts.

All writable columns are randomized. GUID keys are generated client-side; identity/computed columns remain database-generated. EF mappings, inherited columns, enum values, and provider conversions are respected. EF relationships and `EntityNameId` names suggest parent mappings. Unmapped GUID references receive random values; existing parent records are not selected automatically.

## Design

`DatabaseFeeder` is a non-web class library organized by model inspection, generation, SQL access, and run coordination. `DatabaseFeeder.WebApp` owns HTTP endpoints, response models, static assets, and startup. The UI uses small native ES modules for table selection, relationship editing, and run progress; no frontend framework or build pipeline.

`samples/DatabaseFeeder.Mock` contains the separate demonstration context and entities. Docker files live under `dev/`. Only the WebApp's optional sample initialization creates a database.

Bulk writes use table locks and bounded 5,000-row batches without EF tracking. All selected schemas are checked before insertion. There is no retry or overall transaction: completed batches remain, and a failed/cancelled active batch may be partially written. Progress counts acknowledged batches. Run history is in memory and is lost on restart.

Supported scope: one GUID primary key and one physical table per entity, one parent mapping per table, acyclic relationships. Inherited columns from an unmapped abstract CLR base are supported. Mapped inheritance, owned graphs, table splitting, custom CLR generators, and multi-parent assignments are outside this scope.

## Verify

```powershell
dotnet build DatabaseFeeder.slnx -c Release
dotnet test DatabaseFeeder.slnx -c Release
```

Set `FEEDER_TEST_CONNECTION_STRING` to enable SQL integration tests. They require CREATE DATABASE permission, create a unique test catalog, and remove only that catalog afterward. Otherwise the SQL tests are explicitly skipped.

`./dev/Measure-Feeder.ps1` appends 250,000 customers and 750,000 related orders through the API. Override `-Customers`, `-Database`, or `-BaseUrl` as needed. It reports elapsed time and acknowledged throughput; results depend on schema, indexes, storage, and machine resources.
