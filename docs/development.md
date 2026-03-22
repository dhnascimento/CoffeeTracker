# Development

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- Git
- A SQLite CLI tool (optional, for inspecting the database)

## Setup

```bash
git clone <repo-url>
cd CoffeeTracker
dotnet restore
dotnet build
```

## Running Locally

### Fetch pipeline

```bash
dotnet run --project src/CoffeeTracker.Cli
```

This will:
1. Create `data/coffee-tracker.db` if it doesn't exist
2. Apply any pending database migrations
3. Load all YAML configs from `config/roasters/`
4. Fetch products from each configured roaster
5. Normalize and persist results

### Blazor dashboard (planned)

```bash
dotnet run --project src/CoffeeTracker.Web
```

### Run tests

```bash
dotnet test
```

## Project Layout — What to Edit Where

| Task | Project | Key Files |
|------|---------|-----------|
| Add a data source adapter | `CoffeeTracker.Pipeline` | `Adapters/`, implement `IDataSource` |
| Change normalization logic | `CoffeeTracker.Pipeline` | `Normalizer.cs` |
| Add/modify a model or interface | `CoffeeTracker.Core` | `Models/`, `Interfaces/` |
| Change database schema | `CoffeeTracker.Data` | `Schema/migrations.sql` |
| Add a repository | `CoffeeTracker.Data` | `Repositories/` |
| Change pipeline orchestration | `CoffeeTracker.Cli` | `Program.cs` |
| Add a new roaster | `config/roasters/` | New YAML file (no code change) |

## Adding a New Adapter

1. Create a class in `CoffeeTracker.Pipeline/Adapters/` implementing `IDataSource`
2. Add the corresponding value to the `AdapterType` enum in `CoffeeTracker.Core/Enums/`
3. Register the adapter in `CoffeeTracker.Cli/Program.cs` DI container
4. Add adapter resolution logic in the CLI pipeline loop

```csharp
// Example: new adapter
public class WooCommerceAdapter : IDataSource
{
    public async Task<IEnumerable<RawProduct>> FetchProductsAsync(RoasterConfig config)
    {
        // Fetch from WooCommerce REST API
        // Return RawProduct records — do NOT normalize here
    }
}
```

## Adding a New Repository

Follow the existing pattern: constructor-inject `DbConnectionFactory`, use Dapper for all queries.

```csharp
public class NewRepository : INewRepository
{
    private readonly DbConnectionFactory _dbFactory;

    public NewRepository(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<Something> GetAsync(int id)
    {
        using var db = _dbFactory.CreateConnection();
        return await db.QuerySingleOrDefaultAsync<Something>(
            "SELECT * FROM SomeTable WHERE Id = @Id", new { Id = id });
    }
}
```

## Code Conventions

- **No EF Core** — use Dapper with explicit SQL for all data access
- **No JavaScript build tooling** — Blazor Server handles all UI interactivity
- **Records for DTOs** — `RawProduct` and `NormalizedProduct` are immutable records
- **Classes for entities** — database entities (`Roaster`, `Product`, etc.) are mutable classes with property setters
- **Adapters never normalize** — adapters return `RawProduct` with original units; the `Normalizer` handles conversion
- **Explicit SQL** — write SQL inline in repository methods, no stored procedures or query builders
- **Snake_case YAML** — config files use `snake_case` field names, mapped automatically by YamlDotNet

## Common Commands

```bash
# Build everything
dotnet build

# Run the fetch pipeline
dotnet run --project src/CoffeeTracker.Cli

# Run the dashboard
dotnet run --project src/CoffeeTracker.Web

# Run all tests
dotnet test

# Build Docker image
docker build -f docker/Dockerfile -t coffee-tracker .

# Inspect the database
sqlite3 data/coffee-tracker.db ".tables"
sqlite3 data/coffee-tracker.db "SELECT COUNT(*) FROM Products;"
```
