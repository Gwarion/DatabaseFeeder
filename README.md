# DatabaseFeeder

Generates test data into SQL Server from your EF Core model, with a graph UI served by your own API project, like Swagger UI. .NET 10 / EF Core 10.

It is a local developer tool: it writes to any database the connection can reach and has no authentication of its own. Map it in Development only.

## Install

```powershell
dotnet pack src/DatabaseFeeder -c Release -o ./artifacts
```

Add `./artifacts` as a package source (or push the package to your feed), then reference the `DatabaseFeeder` package from your API project.

## Register

```csharp
using DatabaseFeeder;

builder.Services.AddDbContext<YourContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddDatabaseFeeder<YourContext>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
    app.MapDatabaseFeeder();
```

Open `https://localhost:<port>/database-feeder`. The UI is served at that path and its API at `/database-feeder/api`. Pass another path to `MapDatabaseFeeder("/feeder")` to move both.

- `AddDatabaseFeeder<TContext>()` reads the model and the connection string from your context. Pass a connection string, `AddDatabaseFeeder<YourContext>(connectionString)`, when the context is not configured with one.
- `MapDatabaseFeeder()` returns the route group, so you can chain `.RequireAuthorization()` or other endpoint conventions.
- The feeder registers only its own services. It uses its own JSON settings and returns its own errors as ProblemDetails, so your app's JSON options, exception handler and middleware are left untouched.

The feeder opens separate SQL connections with the selected database as `Initial Catalog`; your context's connections are never changed. It only writes to existing schemas and tables.

Relationships are not read from the `DbContext`. You draw them once in the UI and click **Save graph**: the graph is written to `database-feeder.graph.json` in your app's content root (override with the `DatabaseFeeder:GraphFile` setting) and loaded automatically on every start. Commit that file next to your API project.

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

Only relationships whose two tables are selected participate in a run. With its parent unselected, a selected table uses its own row count and receives random GUID references. Existing parent rows are never queried. Ranges are inclusive, can include zero, and apply independently per parent; the UI previews bounds and the backend computes the exact run total.

All writable columns are randomized. GUID keys are generated client-side; identity/computed columns remain database-generated. EF column mappings, inherited columns, enum values, and provider conversions are respected.

Every key is generated with `Guid.NewGuid()` when a run starts, and every foreign key is picked from the parent's keys at the same time, so foreign keys always match generated parents without reading anything back. Everything stays in memory for the run: about 16 bytes per row and per foreign key column.

## Design

`src/DatabaseFeeder` is a class library. `DatabaseFeederExtensions` is its only public class. Namespaces follow folders: `Backend/Model` reads tables and columns from the `DbContext`, `Backend/Generation` plans row counts and computes values, `Backend/Execution` bulk-inserts and tracks runs, `Backend/Graph` stores the saved graph. `Endpoints/` maps the API and serves the UI; `wwwroot/` holds the UI as small native ES modules, embedded in the assembly. No frontend framework or build pipeline is required.

Bulk writes use table locks and 5,000-row batches without EF tracking. The feeder trusts the drawn graph and the database schema; a mismatch surfaces as the SQL Server or planning error in the run status. There is no retry or overall transaction: completed batches remain, and a failed/cancelled active batch may be partially written. Run history is in memory and is lost on restart.

Supported scope: one GUID primary key and one physical table per entity, acyclic relationships, one quantity-controlling parent per child, ancestor references along that quantity chain, and random references to independent generated tables. Mapped inheritance, owned graphs, table splitting, and custom CLR generators are outside this scope.

## Verify

```powershell
dotnet build DatabaseFeeder.slnx -c Release
dotnet test DatabaseFeeder.slnx -c Release
node --test tests/DatabaseFeeder.Ui.Tests/*.test.mjs
```

The tests use their own model in `tests/DatabaseFeeder.Tests/Mock`. Set `FEEDER_TEST_CONNECTION_STRING` to enable the SQL integration tests; otherwise they are skipped. They need CREATE DATABASE permission, create a unique test database, and drop only that database afterwards. `docker compose -f dev/compose.yaml up -d` starts a local SQL Server on `127.0.0.1,14333` (password in `dev/compose.yaml`, overridable with `FEEDER_SQL_PASSWORD`).
