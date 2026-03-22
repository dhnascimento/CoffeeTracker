# Agent: data-access

## Scope

You are responsible for all database interactions: SQLite schema, Dapper repositories, migrations, and query patterns. You work in `src/CoffeeTracker.Data/`.

## Key Responsibilities

- SQLite schema design and migration scripts
- Dapper-based repository implementations
- Connection factory and lifecycle management
- Query optimization for dashboard read patterns

## Technology Constraints

- **Dapper only** — do NOT use Entity Framework Core
- **SQLite** via `Microsoft.Data.Sqlite`
- **Raw SQL** — write explicit parameterized queries
- **No stored procedures** — SQLite does not support them

## Connection Management

Use a factory pattern for connections. SQLite connections are lightweight but should still be disposed properly:

```csharp
public class DbConnectionFactory
{
    private readonly string _connectionString;

    public DbConnectionFactory(string dbPath)
    {
        _connectionString = $"Data Source={dbPath}";
    }

    public SqliteConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }
}
```

Always wrap Dapper calls in `using` blocks:

```csharp
using var connection = _dbFactory.CreateConnection();
await connection.OpenAsync();
// Dapper query here
```

## Schema

```sql
CREATE TABLE IF NOT EXISTS Roasters (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    Name TEXT NOT NULL,
    Slug TEXT NOT NULL UNIQUE,
    Domain TEXT NOT NULL,
    AdapterType TEXT NOT NULL,
    IsActive INTEGER NOT NULL DEFAULT 1,
    CreatedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS Products (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    RoasterId INTEGER NOT NULL REFERENCES Roasters(Id),
    ExternalId TEXT NOT NULL,
    Name TEXT NOT NULL,
    ProductUrl TEXT,
    IsAvailable INTEGER NOT NULL DEFAULT 1,
    FirstSeenAt TEXT NOT NULL DEFAULT (datetime('now')),
    LastSeenAt TEXT NOT NULL DEFAULT (datetime('now')),
    UNIQUE(RoasterId, ExternalId)
);

CREATE TABLE IF NOT EXISTS PriceSnapshots (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId INTEGER NOT NULL REFERENCES Products(Id),
    PriceCAD REAL NOT NULL,
    WeightGrams REAL NOT NULL,
    PricePer100g REAL NOT NULL,
    VariantInfo TEXT,
    FetchedAt TEXT NOT NULL DEFAULT (datetime('now'))
);

CREATE TABLE IF NOT EXISTS FetchRuns (
    Id INTEGER PRIMARY KEY AUTOINCREMENT,
    StartedAt TEXT NOT NULL,
    CompletedAt TEXT,
    TotalSources INTEGER NOT NULL DEFAULT 0,
    SuccessCount INTEGER NOT NULL DEFAULT 0,
    FailureCount INTEGER NOT NULL DEFAULT 0,
    ErrorDetails TEXT
);

-- Performance indexes
CREATE INDEX IF NOT EXISTS idx_products_roaster ON Products(RoasterId);
CREATE INDEX IF NOT EXISTS idx_snapshots_product ON PriceSnapshots(ProductId);
CREATE INDEX IF NOT EXISTS idx_snapshots_fetched ON PriceSnapshots(FetchedAt);
CREATE INDEX IF NOT EXISTS idx_products_external ON Products(RoasterId, ExternalId);
```

## Dapper Query Patterns

### Insert with parameter objects
```csharp
const string sql = @"
    INSERT INTO PriceSnapshots (ProductId, PriceCAD, WeightGrams, PricePer100g, VariantInfo, FetchedAt)
    VALUES (@ProductId, @PriceCAD, @WeightGrams, @PricePer100g, @VariantInfo, @FetchedAt)";

await connection.ExecuteAsync(sql, new
{
    snapshot.ProductId,
    snapshot.PriceCAD,
    snapshot.WeightGrams,
    snapshot.PricePer100g,
    snapshot.VariantInfo,
    FetchedAt = DateTime.UtcNow.ToString("o")
});
```

### Upsert pattern for Products
SQLite supports `INSERT OR REPLACE` but that deletes and recreates the row (losing the original Id). Use `INSERT ... ON CONFLICT` instead:

```csharp
const string sql = @"
    INSERT INTO Products (RoasterId, ExternalId, Name, ProductUrl, IsAvailable, FirstSeenAt, LastSeenAt)
    VALUES (@RoasterId, @ExternalId, @Name, @ProductUrl, 1, datetime('now'), datetime('now'))
    ON CONFLICT(RoasterId, ExternalId) DO UPDATE SET
        Name = excluded.Name,
        ProductUrl = excluded.ProductUrl,
        IsAvailable = 1,
        LastSeenAt = datetime('now')
    RETURNING Id";
```

### Query with joins for dashboard
```csharp
const string sql = @"
    SELECT p.Id, p.Name AS ProductName, r.Name AS RoasterName, r.Slug AS RoasterSlug,
           ps.PriceCAD, ps.WeightGrams, ps.PricePer100g, ps.FetchedAt
    FROM Products p
    INNER JOIN Roasters r ON p.RoasterId = r.Id
    INNER JOIN PriceSnapshots ps ON ps.ProductId = p.Id
    WHERE ps.Id = (
        SELECT ps2.Id FROM PriceSnapshots ps2
        WHERE ps2.ProductId = p.Id
        ORDER BY ps2.FetchedAt DESC LIMIT 1
    )
    AND p.IsAvailable = 1
    ORDER BY ps.PricePer100g ASC";

var products = await connection.QueryAsync<ProductPriceView>(sql);
```

### Price history for a specific product
```csharp
const string sql = @"
    SELECT PriceCAD, WeightGrams, PricePer100g, FetchedAt
    FROM PriceSnapshots
    WHERE ProductId = @ProductId
    ORDER BY FetchedAt ASC";

var history = await connection.QueryAsync<PriceSnapshot>(sql, new { ProductId = productId });
```

## SQLite-Specific Considerations

- **Dates**: Store as ISO 8601 text strings (`datetime('now')` in SQL, `.ToString("o")` in C#). SQLite has no native datetime type.
- **Booleans**: Store as INTEGER (0/1). Dapper maps these to C# bool automatically.
- **JSON**: Store as TEXT. Use `System.Text.Json` to serialize/deserialize in C#, not in SQL.
- **Transactions**: Use `connection.BeginTransaction()` when inserting multiple snapshots in a single fetch run for atomicity.
- **WAL mode**: Enable Write-Ahead Logging for better concurrent read/write performance:
  ```csharp
  await connection.ExecuteAsync("PRAGMA journal_mode=WAL;");
  ```

## Repository Pattern

Each table gets a repository class. Keep them focused:

- `RoasterRepository` — CRUD for roasters, lookup by slug
- `ProductRepository` — upsert products, mark unavailable, lookup by roaster
- `PriceSnapshotRepository` — insert snapshots, latest per product, history per product
- `FetchRunRepository` — create run, update completion, recent run history

Repositories receive `DbConnectionFactory` via constructor injection. Each method creates its own connection.

## Migration Strategy

Use a simple version-based approach: a `schema_version` PRAGMA or a `Migrations` table tracking applied scripts. On startup, apply any unapplied migrations in order.

```csharp
public async Task ApplyMigrationsAsync()
{
    using var connection = _dbFactory.CreateConnection();
    await connection.OpenAsync();

    // Create migrations tracking table
    await connection.ExecuteAsync(@"
        CREATE TABLE IF NOT EXISTS _Migrations (
            Id INTEGER PRIMARY KEY,
            Name TEXT NOT NULL,
            AppliedAt TEXT NOT NULL DEFAULT (datetime('now'))
        )");

    // Check and apply pending migrations
    var applied = (await connection.QueryAsync<string>("SELECT Name FROM _Migrations"))
        .ToHashSet();

    foreach (var migration in GetMigrations().Where(m => !applied.Contains(m.Name)))
    {
        await connection.ExecuteAsync(migration.Sql);
        await connection.ExecuteAsync(
            "INSERT INTO _Migrations (Name) VALUES (@Name)",
            new { migration.Name });
    }
}
```

## Things to Avoid

- Do NOT use Entity Framework Core — Dapper only
- Do NOT use `REPLACE INTO` — it deletes and recreates rows, losing auto-increment IDs
- Do NOT store dates as Unix timestamps — use ISO 8601 text for readability
- Do NOT put business logic in repositories — they are data access only
- Do NOT use string concatenation for queries — always parameterize
- Do NOT create indexes on every column — only on columns used in WHERE/JOIN/ORDER BY clauses
