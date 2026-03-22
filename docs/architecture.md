# Architecture

## Overview

CoffeeTracker is a modular monolith with a pipeline data flow. Each component has a clear responsibility and communicates through well-defined interfaces. The system is designed so that adding a new roaster requires only a YAML config file — no code changes.

## Pipeline Stages

```
┌──────────┐    ┌──────────┐    ┌───────────┐    ┌──────────┐    ┌──────────┐    ┌──────────┐
│  Config  │───>│  Fetch   │───>│ Normalize │───>│ Persist  │───>│ Evaluate │───>│  Notify  │
│          │    │          │    │           │    │          │    │          │    │          │
│ YAML     │    │ Adapters │    │ Units &   │    │ SQLite   │    │ Anomaly  │    │ Telegram │
│ configs  │    │ (Shopify,│    │ currency  │    │ via      │    │ detect   │    │ alerts   │
│          │    │ Scraper) │    │ conversion│    │ Dapper   │    │ (planned)│    │ (planned)│
└──────────┘    └──────────┘    └───────────┘    └──────────┘    └──────────┘    └──────────┘
```

1. **Config** — `ConfigLoader` reads YAML files from `config/roasters/` and deserializes them into `RoasterConfig` objects
2. **Fetch** — An adapter (`ShopifyAdapter` or `ScraperAdapter`) fetches raw product data from the roaster's website
3. **Normalize** — The `Normalizer` converts raw products to a standard format: weight in grams, price in CAD, price-per-100g calculated
4. **Persist** — Repositories upsert roasters and products, then insert immutable price snapshots
5. **Evaluate** — Anomaly detection compares new prices against history (planned)
6. **Notify** — Telegram bot sends alerts for significant price changes or failures (planned)

## Project Structure

```
CoffeeTracker/
├── src/
│   ├── CoffeeTracker.Core/           # Shared contracts — zero dependencies
│   │   ├── Interfaces/               # IDataSource, INormalizer, repository interfaces
│   │   ├── Models/                   # RawProduct, NormalizedProduct, entity classes
│   │   └── Enums/                    # AdapterType (Shopify, Scraper)
│   │
│   ├── CoffeeTracker.Data/           # Data access layer
│   │   ├── DbConnectionFactory.cs    # Creates SQLite connections
│   │   ├── MigrationRunner.cs        # Applies embedded SQL migrations
│   │   ├── Repositories/             # Dapper-based repositories
│   │   └── Schema/
│   │       └── migrations.sql        # DDL: tables, indexes, migration tracking
│   │
│   ├── CoffeeTracker.Pipeline/       # Data ingestion pipeline
│   │   ├── Adapters/
│   │   │   ├── ShopifyAdapter.cs     # Fetches from Shopify /products.json API
│   │   │   └── ScraperAdapter.cs     # HTML scraping via AngleSharp (planned)
│   │   ├── Normalizer.cs             # Unit conversion, price-per-100g calculation
│   │   └── Configuration/
│   │       └── ConfigLoader.cs       # YAML deserialization with YamlDotNet
│   │
│   ├── CoffeeTracker.Cli/            # CLI entry point
│   │   └── Program.cs                # DI wiring, migration, pipeline orchestration
│   │
│   ├── CoffeeTracker.Web/            # Blazor Server dashboard (planned)
│   └── CoffeeTracker.Notifications/  # Telegram bot, anomaly detection (planned)
│
├── config/roasters/                   # Per-roaster YAML configuration files
├── data/                              # SQLite database file location
└── tests/                             # Test projects (planned)
```

## Dependency Graph

```
CoffeeTracker.Cli
├── CoffeeTracker.Core
├── CoffeeTracker.Data
│   └── CoffeeTracker.Core
└── CoffeeTracker.Pipeline
    └── CoffeeTracker.Core
```

`Core` has no project dependencies — it defines the shared contracts. `Data` and `Pipeline` each depend only on `Core`. `Cli` depends on all three to wire everything together.

## Key Interfaces

### IDataSource

```csharp
public interface IDataSource
{
    Task<IEnumerable<RawProduct>> FetchProductsAsync(RoasterConfig config);
}
```

The core adapter contract. Each data source (Shopify API, HTML scraper) implements this interface. Adapters receive a `RoasterConfig` and return raw, un-normalized product data.

### INormalizer

```csharp
public interface INormalizer
{
    NormalizedProduct Normalize(RawProduct raw);
}
```

Converts raw adapter output into a standard format with consistent units. The normalizer is the single place where unit conversion logic lives.

### Repository Interfaces

- **IRoasterRepository** — Upsert roasters from config, query active roasters
- **IProductRepository** — Upsert products, query by roaster, mark unavailable products
- **IPriceSnapshotRepository** — Insert snapshots (immutable), query latest and history
- **IFetchRunRepository** — Create runs, update completion status, query recent runs

## Data Models

### Pipeline Flow: RawProduct → NormalizedProduct

```
Adapter output (RawProduct)          Normalizer output (NormalizedProduct)
─────────────────────────            ────────────────────────────────────
ExternalId: "123-456"          ───>  ExternalId: "123-456"
Name: "Ethiopia Yirgacheffe"  ───>  Name: "Ethiopia Yirgacheffe"
Price: 22.00                        PriceCAD: 22.00
Weight: 12.0                        WeightGrams: 340.19
WeightUnit: "oz"                    PricePer100g: 6.47
Currency: "CAD"               ───>  ProductUrl: "https://..."
ProductUrl: "https://..."     ───>  VariantJson: "340g"
VariantJson: "340g"
```

### Entity Models (persisted to SQLite)

- **Roaster** — Identity and status (Id, Name, Slug, Domain, AdapterType, IsActive)
- **Product** — A specific coffee product linked to a roaster (ExternalId, Name, availability tracking)
- **PriceSnapshot** — A single price observation at a point in time (immutable, insert-only)
- **FetchRun** — An audit record of a pipeline execution (timing, success/failure counts)

## Adapter Pattern

Adapters are resolved by the `AdapterType` field in each roaster's YAML config:

- **`shopify`** — Uses the Shopify `/products.json` API with pagination. Handles variants, filters unavailable products, and extracts weight from the `grams` field. Most Toronto roasters use Shopify.
- **`scraper`** — Uses AngleSharp to parse HTML with CSS selectors defined in the YAML config (planned).

The CLI resolves the correct adapter at runtime based on the config's `adapter_type` field.

## Normalization Rules

The `Normalizer` applies these conversions:

| Input Unit | Multiplier to Grams |
|-----------|-------------------|
| `g`       | 1.0               |
| `oz`      | 28.3495           |
| `lb`      | 453.592           |
| `kg`      | 1000.0            |

**Price-per-100g** = (PriceCAD / WeightGrams) × 100

Products with zero or negative weight/price are skipped and logged as warnings.

All Toronto roasters price in CAD, so no currency conversion is currently applied.

## Design Rules

1. **Adapters never normalize** — Adapters return `RawProduct` with original units. The `Normalizer` is the single place for unit conversion and price calculation.

2. **One source failing never stops the pipeline** — Each roaster is wrapped in its own try/catch in the CLI orchestration loop. Failures are logged and recorded in the `FetchRun`, but processing continues.

3. **PriceSnapshots are immutable** — Snapshots are insert-only. They are never updated or deleted. This preserves a complete price history for trend analysis.

4. **Config drives behavior** — Adding a new roaster requires only a new YAML file in `config/roasters/`. No code changes, no recompilation needed.

5. **Notify on anomaly, log on success** — Telegram notifications are reserved for failures and noteworthy price changes. Normal successful fetches are logged but don't generate alerts.

6. **No EF Core** — All data access uses Dapper with explicit SQL. This keeps queries visible, debuggable, and optimized for SQLite.

7. **No JavaScript build tooling** — The Blazor Server dashboard handles all UI interactivity server-side. No npm, no webpack, no JS framework.
