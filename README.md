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

- `AddDatabaseFeeder<TContext>()` reads the model and the connection string from your context. Pass a connection string, `AddDatabaseFeeder<YourContext>(connectionString)` or `options => options.UseConnectionString(...)`, when the context is not configured with one.
- The model is read once when the app starts, so a misconfigured generator fails at startup instead of on the first request.
- `MapDatabaseFeeder()` returns the route group, so you can chain `.RequireAuthorization()` or other endpoint conventions.
- The feeder registers only its own services. It uses its own JSON settings and returns its own errors as ProblemDetails, so your app's JSON options, exception handler and middleware are left untouched.

The feeder opens separate SQL connections with the selected database as `Initial Catalog`; your context's connections are never changed. It only writes to existing schemas and tables.

Relationships are not read from the `DbContext`. You draw them once in the UI and click **Save graph**: the graph is written to `database-feeder.graph.json` in your app's content root (override with the `DatabaseFeeder:GraphFile` setting) and loaded automatically on every start. Commit that file next to your API project.

### Foreign key constraints

By default rows are inserted as generated: SQL Server does not check foreign keys (or CHECK constraints) during the bulk insert and marks them as not trusted. That lets you feed a single child table, whose unlinked foreign keys get random values.

Call `EnableForeignKeyConstraints()` when the inserted data must be consistent:

```csharp
builder.Services.AddDatabaseFeeder<YourContext>(options => options.EnableForeignKeyConstraints());
```

Every insert then checks the constraints. Before anything is deleted or inserted, the run fails if a required foreign key column is not linked to a selected parent table in the graph and has no custom generator, with a message such as `Orders.CustomerId needs a link to Customers`. An unlinked nullable foreign key (`Users.ManagerId`) is written as `NULL` instead of a random value; link it or give it a custom generator to fill it.

### Custom value generators

Every column gets a random value by default. To choose the values of a property without adding attributes to your model, set a generator when you register the feeder:

```csharp
builder.Services.AddDatabaseFeeder<YourContext>(feeder => feeder
    .Property((User u) => u.Email, value => $"user{value.Row}@test.local")                         // value.Row is the row index in this run
    .Property((User u) => u.FirstName, () => FirstNames[Random.Shared.Next(FirstNames.Length)])
    .Property((EntityBase e) => e.CreatedAt, () => DateTime.UtcNow.AddDays(-Random.Shared.Next(30))) // applies to every derived entity
    .Property<Order>("TenantId", _ => KnownTenantId));                                             // shadow property, by name
```

- The selector must be a direct property with its entity type written out (`(User u) => u.Email`), so the entity is inferred. The generator's return type is the property's type, so a mismatch does not compile.
- Setting a generator again for the same entity and property replaces the earlier one.
- `ValueContext` gives `Row` and `RowCount`. Use `Random.Shared` for random values.
- A generator set on a derived entity wins over one set on its base class.
- Primary keys and database-generated columns (identity, computed, rowversion) cannot have a generator; the feeder fails at startup if one does.
- A column with a SQL default (`HasDefaultValue`, `HasDefaultValueSql`) keeps that default on every row, unless it has a generator.
- On a foreign key, the generator is used only when the run does not link that foreign key to a parent table; a linked foreign key always points at a generated parent. The UI shows **Custom** instead of **Random GUID** on such a property.
- Returning `null` for a non-nullable column fails the run with the property's name.

## Use

1. Select an accessible writable database.
2. Select the tables to populate. All model tables remain available, including unmapped tables.
3. Drag a child's GUID column onto a parent's primary key in the graph (or the other way round) to link them.
4. Pick the kind of each relationship:
   - **Generated parent · children per row** (`quantity`): child rows are generated per parent row, between a minimum and a maximum. One per child table; it drives the child's row count.
   - **Generated parent · same ancestor** (`ancestor`): follows the quantity chain (Computer.UserId uses its Account's User).
   - **Generated parent · random row** (`random`): picks any row generated in the same run for an independent table (OrderLine.ProductId picks a Product). A table linked to itself (Users.ManagerId) only has this kind: each row picks a row generated before it, and the first row points to itself.
   - **Existing parent · random row** (`existing`): picks any row already in the parent table, which must not be selected for the run (feed `Orders` alone against your real `Customers`). The parent's keys are read once when the run starts (about 16 bytes per row); the run fails if the parent table is empty.
5. Set row counts on root tables.
6. **Save graph** once; it reloads on every start. **Export graph** and **Import graph** move a graph between machines.
7. **Generate** and monitor the run. Cancellation retains completed inserts. Check **Empty tables first** to delete the selected tables' rows before inserting.
8. **Empty tables** deletes every row of the selected tables without generating anything.

While tables are emptied, the progress ring shows rows deleted out of the rows the tables held when the delete started (read from `sys.partitions`), then switches to rows inserted. Tables are emptied in batches of 50,000 rows, in the order they are selected. The delete always ignores foreign keys, even with `EnableForeignKeyConstraints()` (which only applies to the insert): the constraints pointing at the emptied tables are turned off (`NOCHECK`) for the delete and turned back on without checking the rows left behind, so they stay not trusted. Rows of unselected tables that pointed at deleted rows (`Departments.HeadUserId` → `Users`) are kept as they are, and `ON DELETE CASCADE` does not run. This needs `ALTER` permission on the referencing tables.

Only relationships whose two tables are selected participate in a run, except **Existing parent · random row**, which applies only while its parent is unselected. With its parent unselected and no such link, a selected table uses its own row count and receives random GUID references. Ranges are inclusive, can include zero, and apply independently per parent; the UI previews bounds and the backend computes the exact run total.

All writable columns are randomized unless a custom generator is configured. Nullable columns are filled too: return `null` from a custom generator to leave some empty, for example `(User u) => u.Email, value => value.Row % 5 == 0 ? null : $"user{value.Row}@test.local"`. GUID keys are generated client-side; identity/computed columns remain database-generated. EF column mappings, inherited columns, enum values, and provider conversions are respected.

Every key is generated with `Guid.NewGuid()` when a run starts, and every foreign key is picked from the parent's keys at the same time, so foreign keys always match generated parents without reading anything back. Everything stays in memory for the run: about 16 bytes per row and per foreign key column.

## Design

`src/DatabaseFeeder` is a class library. Its public API is `DatabaseFeederExtensions` and the generator configuration in `Configuration/`. Namespaces follow folders: `Backend/Model` reads tables and columns from the `DbContext`, `Backend/Generation` plans row counts and computes values, `Backend/Execution` bulk-inserts and tracks runs, `Backend/Graph` stores the saved graph. `Endpoints/` maps the API and serves the UI; `wwwroot/` holds the UI as small native ES modules, embedded in the assembly. No frontend framework or build pipeline is required.

Bulk writes use table locks and 5,000-row batches without EF tracking. The feeder trusts the drawn graph and the database schema; a mismatch surfaces as the SQL Server or planning error in the run status. There is no retry or overall transaction: completed batches remain, and a failed/cancelled active batch may be partially written. Only the latest run is kept, in memory, for the UI to poll; one run at a time.

Supported scope: one GUID primary key and one physical table per entity (entities without a primary key are left out), acyclic relationships apart from a table linked to itself, one quantity-controlling parent per child, ancestor references along that quantity chain, random references to independent generated tables, and references to rows already in an unselected parent table. Mapped inheritance, owned graphs and table splitting are outside this scope.

## Verify

```powershell
dotnet build DatabaseFeeder.slnx -c Release
dotnet test DatabaseFeeder.slnx -c Release
node --test tests/DatabaseFeeder.Ui.Tests/*.test.mjs
```

The tests use their own model in `tests/DatabaseFeeder.Tests/Mock`. Set `FEEDER_TEST_CONNECTION_STRING` to enable the SQL integration tests; otherwise they are skipped. They need CREATE DATABASE permission, create a unique test database, and drop only that database afterwards. `docker compose -f dev/compose.yaml up -d` starts a local SQL Server on `127.0.0.1,14333` (password in `dev/compose.yaml`, overridable with `FEEDER_SQL_PASSWORD`).
