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

Initialization is optional after the first start. It creates a new database; it does not migrate an older sample schema. To try the added User/Account/Computer model while preserving previous sample data, set `ConnectionStrings__Database` to a new database name before starting with sample initialization. SQL listens on `127.0.0.1,14333`. Sample credentials are in appsettings.json and Compose; `FEEDER_SQL_PASSWORD` overrides the Compose password. Match that value in the local host configuration when running Kestrel.

`docker compose -f dev/compose.yaml down` stops the stack and preserves data. Adding `--volumes` deletes sample data. Both ports bind to loopback; the app is an unauthenticated local developer tool.

## Integrate

Use `src/DatabaseFeeder.WebApp` as the local host. Replace its Mock project reference with your model assembly and replace the `MockDbContext` registration in `Program.cs` with your context. Remove the sample initialization block and `Initialization/SampleDatabase.cs` when using your own model.

The WebApp contains both backend and UI in one application project. Its startup is:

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
app.UseExceptionHandler();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapDatabaseFeeder();
app.Run();
```

Keep your existing context registration, including any DI dependencies. Configure the connection string in JSON. The context supplies the finalized model; the feeder uses separate SQL connections with the selected database as `Initial Catalog`. Pooled context connections are never changed. The UI occupies `/`, the API `/api/feeder`.

Relationships are not read from the `DbContext`. You draw them once in the UI and click **Save graph**: the graph is written to `database-feeder.graph.json` in the app's content root (override with `DatabaseFeeder:GraphFile`) and loaded automatically on every start. Commit that file next to your host.

## Use

1. Select an accessible writable database.
2. Select the tables to populate. All model tables remain available, including unmapped tables.
3. Draw a connection from a child's GUID property to a parent's GUID key, or use the relationship editor.
4. Pick the kind of each relationship:
   - **Children per parent** (`quantity`): child rows are generated per parent row, between a minimum and a maximum. One per child table; it drives the child's row count.
   - **Ancestor reference** (`ancestor`): follows the quantity chain (Computer.UserId uses its Account's User).
   - **Random generated parent** (`random`): picks any row generated in the same run for an independent table (OrderLine.ProductId picks a Product).
5. Set row counts on root tables.
6. **Save graph** once; it reloads on every start. **Export graph** and **Import graph** move a graph between machines.
7. Generate and monitor the run. Cancellation retains completed inserts.

`samples/ownership.graph.json` and `samples/orders-products.graph.json` are ready-to-import examples. The first has 1,000 users, one account per user, and 2–5 computers per account with matching UserId references.

Only relationships whose two tables are selected participate in a run. With its parent unselected, a selected table uses its own row count and receives random GUID references. Existing parent rows are never queried. Selection changes preserve saved mappings. Ranges are inclusive, can include zero, and apply independently per parent; the UI previews bounds and the backend computes the exact run total.

All writable columns are randomized. GUID keys are generated client-side; identity/computed columns remain database-generated. EF column mappings, inherited columns, enum values, and provider conversions are respected. GUID properties without a drawn relationship receive random values; existing parent records are not selected automatically.

Every key is generated with `Guid.NewGuid()` when a run starts, and every foreign key is picked from the parent's keys at the same time, so foreign keys always match generated parents without reading anything back. Everything stays in memory for the run: about 16 bytes per row and per foreign key column, and one table holds at most about 2 billion rows.

## Design

`src/DatabaseFeeder.WebApp` is the single application project. Namespaces follow folders: `Backend/Model` reads tables and columns from the `DbContext`, `Backend/Generation` plans row counts and computes values, `Backend/Execution` bulk-inserts and tracks runs, `Backend/Graph` stores the saved graph, `Backend/Configuration` registers services. `Endpoints/` contains the HTTP endpoints and their response records; `wwwroot/` contains the graph editor as small native ES modules. No frontend framework or build pipeline is required.

`samples/DatabaseFeeder.Mock` contains the separate demonstration context and entities. Docker files live under `dev/`. Only the WebApp's optional sample initialization creates a database.

Bulk writes use table locks and 5,000-row batches without EF tracking. The feeder trusts the drawn graph and the database schema; a mismatch surfaces as the SQL Server or planning error in the run status. There is no retry or overall transaction: completed batches remain, and a failed/cancelled active batch may be partially written. Progress counts acknowledged batches. Run history is in memory and is lost on restart.

Supported scope: one GUID primary key and one physical table per entity, acyclic relationships, one quantity-controlling parent per child, ancestor references along that quantity chain, and random references to independent generated tables. Inherited columns from an unmapped abstract CLR base are supported. Mapped inheritance, owned graphs, table splitting, and custom CLR generators are outside this scope.

## Verify

```powershell
dotnet build DatabaseFeeder.slnx -c Release
dotnet test DatabaseFeeder.slnx -c Release
node --test tests/DatabaseFeeder.Ui.Tests/*.test.mjs
```

Set `FEEDER_TEST_CONNECTION_STRING` to enable SQL integration tests. They require CREATE DATABASE permission, create a unique test catalog, and remove only that catalog afterward. Otherwise the SQL tests are explicitly skipped.

`./dev/Measure-Feeder.ps1` appends 250,000 customers and 750,000 related orders through the API. Override `-Customers`, `-Database`, or `-BaseUrl` as needed. It reports elapsed time and acknowledged throughput; results depend on schema, indexes, storage, and machine resources.
