# DatabaseFeeder

Local SQL Server data generation from an existing EF Core model. Targets .NET 10 / EF Core 10; .NET 9 is not currently supported.

## Run the sample

With Docker Desktop running Linux containers:

```powershell
docker compose -f dev/compose.yaml up --build -d
```

Open http://localhost:5232. The sample host creates `DatabaseFeederSample` and its `sample` schema. The reusable feeder never creates databases, schemas, or tables.

To run the web host directly with only SQL Server in Docker:

```powershell
docker compose -f dev/compose.yaml up -d sql
dotnet run --project samples/DatabaseFeeder.Sample -- --Sample:InitializeDatabase=true
```

Subsequent starts can omit the initialization argument. SQL Server is exposed at `127.0.0.1,14333`; explicit IPv4 avoids host-specific localhost resolution issues. The sample-only credentials are in appsettings.json and Compose; `FEEDER_SQL_PASSWORD` overrides the Compose password (update the local host connection string to match). Ports bind to loopback. Keep this unauthenticated developer tool local.

Stop containers with `docker compose -f dev/compose.yaml down`. Data remains in the named volume. Adding `--volumes` deliberately deletes that sample data.

## Integrate your model

Copy/reference `src/DatabaseFeeder/DatabaseFeeder.csproj` from a separate ASP.NET Core host in your solution. Reference the assembly containing your context and keep your existing DI registration:

```csharp
using DatabaseFeeder;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Database")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Database.");

builder.Services.AddDbContextPool<YourContext>(options =>
    options.UseSqlServer(connectionString));
builder.Services.AddDatabaseFeeder<YourContext>();

var app = builder.Build();
app.MapDatabaseFeeder();
app.Run();
```

Set `ConnectionStrings:Database` in your host's JSON configuration. Registration using `(provider, options)` and extra DI dependencies also works. Configuration is checked at startup with an actionable error. The context supplies finalized model metadata and the connection string; its pooled connection is never changed. Database selection changes `Initial Catalog` on a separate SqlClient connection. The UI occupies `/` and the API `/api/feeder`.

## Generation

- Select an accessible writable user database discovered through `sys.databases`.
- Select tables and row counts. Properties default to random generation; supply fixed values or explicit null for nullable columns.
- Map one parent per selected child table, selecting the child GUID property. Default: three children per parent. Child count is derived from parent count; parents are inserted first.
- EF relationships and `EntityNameId` scalar properties suggest mappings. Unmapped GUID properties remain random and do not reference existing rows. A fixed GUID can reference a known existing row.
- GUID primary keys are generated client-side. Identity, computed, and other server-generated columns are omitted. EF column/schema mappings, inherited mapped columns, enum values, and provider conversions are respected.
- All selected tables undergo schema checks before insertion. No migrations or schema changes are performed by the feeder.
- One run at a time; progress, cancellation, and the last 20 runs are held in memory. Restarting the process loses run history.

Bulk writes use SqlBulkCopy with table locks and bounded 5,000-row batches, without EF tracking. No retry or overall transaction is used. Completed batches remain on failure/cancellation; the active batch may be partially written. Progress counts acknowledged batches and can therefore understate rows present after a failure.

Current boundaries: one GUID primary key per entity, one physical table per entity, one configured parent per table, no cycles, no automatic selection from existing parent rows. Shared-table/inheritance mappings, owned graphs, spatial/custom CLR generators, and multi-parent relationship assignment need explicit extensions. Abstract base classes containing inherited columns are supported.

## Project boundaries

- `src/DatabaseFeeder`: reusable UI and services. Model inspection, generation planning, value generation, SQL insertion, and run coordination are separate components.
- `samples/DatabaseFeeder.Mock`: independent EF model (Customer, Order, Product, OrderLine) with inherited columns, GUID keys, clustered identity indexes, enum-to-tinyint conversion, and mixed relationship declarations.
- `samples/DatabaseFeeder.Sample`: host wiring and opt-in sample database initialization. Removes the sample EF foreign-key constraint to match the intended local environment.
- `tests/DatabaseFeeder.Tests`: mapping/planning tests and optional SQL integration tests.
- `dev`: optional Docker setup; not required by the reusable project.

## Verify

```powershell
dotnet build DatabaseFeeder.slnx
dotnet test DatabaseFeeder.slnx
```

SQL integration tests use `FEEDER_TEST_CONNECTION_STRING` for server access and require CREATE DATABASE permission. They create a unique `DatabaseFeederTests_<guid>` catalog and remove only that catalog afterward; the configured initial catalog is not modified. Without the variable, the SQL test is explicitly skipped.

SQL container configuration follows [Microsoft's SQL Server Docker documentation](https://learn.microsoft.com/sql/linux/quickstart-install-connect-docker).

## Sample volume check

`./dev/Measure-Feeder.ps1` appends 250,000 customers and 750,000 related orders through the HTTP API. Override `-Customers`, `-Database`, or `-BaseUrl` as needed. It reports server-measured elapsed time and acknowledged rows per second.

The initial local Docker run inserted 1,000,000 rows in 7.52 seconds (~133,000 rows/second). Direct SQL assertions confirmed exact counts, three orders per customer, no orphan references, and positive generated identities. This is a sample workload measurement, not a general performance guarantee; schema, indexes, storage, and machine resources affect throughput.

