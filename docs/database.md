# Database

## Overview

CoffeeTracker uses SQLite as its database, stored at `data/coffee-tracker.db`. All data access is through Dapper with explicit SQL — no ORM, no Entity Framework. The schema is managed by an embedded migration runner that applies DDL on startup.

## Schema

### Roasters

Stores roaster identity and status.

```sql
CREATE TABLE IF NOT EXISTS Roasters (
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    Name        TEXT    NOT NULL,
    Slug        TEXT    NOT NULL UNIQUE,
    Domain      TEXT    NOT NULL,
    AdapterType TEXT    NOT NULL,
    IsActive    INTEGER NOT NULL DEFAULT 1,
    CreatedAt   TEXT    NOT NULL DEFAULT (datetime('now'))
);
```

| Column | Description |
|--------|-------------|
| `Id` | Auto-incrementing primary key |
| `Name` | Display name (e.g., "Pilot Coffee Roasters") |
| `Slug` | Unique URL-safe identifier, used for upserts |
| `Domain` | Website domain for API/scraping |
| `AdapterType` | `Shopify` or `Scraper` |
| `IsActive` | 1 = active, 0 = disabled |
| `CreatedAt` | ISO 8601 timestamp of first insert |

### Products

Products linked to roasters, with availability tracking.

```sql
CREATE TABLE IF NOT EXISTS Products (
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    RoasterId   INTEGER NOT NULL REFERENCES Roasters(Id),
    ExternalId  TEXT    NOT NULL,
    Name        TEXT    NOT NULL,
    ProductUrl  TEXT,
    IsAvailable INTEGER NOT NULL DEFAULT 1,
    FirstSeenAt TEXT    NOT NULL DEFAULT (datetime('now')),
    LastSeenAt  TEXT    NOT NULL DEFAULT (datetime('now')),
    UNIQUE(RoasterId, ExternalId)
);
```

| Column | Description |
|--------|-------------|
| `Id` | Auto-incrementing primary key |
| `RoasterId` | Foreign key to `Roasters` |
| `ExternalId` | Source-specific ID (e.g., Shopify `"{productId}-{variantId}"`) |
| `Name` | Product name from the source |
| `ProductUrl` | Link to the product page |
| `IsAvailable` | 1 = currently listed, 0 = no longer found in latest fetch |
| `FirstSeenAt` | When the product was first discovered |
| `LastSeenAt` | Updated on each successful fetch |

### PriceSnapshots

Immutable price history. Rows are inserted, never updated or deleted.

```sql
CREATE TABLE IF NOT EXISTS PriceSnapshots (
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    ProductId   INTEGER NOT NULL REFERENCES Products(Id),
    PriceCAD    REAL    NOT NULL,
    WeightGrams REAL    NOT NULL,
    PricePer100g REAL   NOT NULL,
    VariantInfo TEXT,
    FetchedAt   TEXT    NOT NULL DEFAULT (datetime('now'))
);
```

| Column | Description |
|--------|-------------|
| `Id` | Auto-incrementing primary key |
| `ProductId` | Foreign key to `Products` |
| `PriceCAD` | Price in Canadian dollars |
| `WeightGrams` | Weight in grams (normalized) |
| `PricePer100g` | Calculated: (PriceCAD / WeightGrams) × 100 |
| `VariantInfo` | Variant description (e.g., "340g"), null for single-variant products |
| `FetchedAt` | UTC timestamp of when this price was observed |

### FetchRuns

Pipeline execution audit log.

```sql
CREATE TABLE IF NOT EXISTS FetchRuns (
    Id           INTEGER PRIMARY KEY AUTOINCREMENT,
    StartedAt    TEXT    NOT NULL DEFAULT (datetime('now')),
    CompletedAt  TEXT,
    TotalSources INTEGER NOT NULL DEFAULT 0,
    SuccessCount INTEGER NOT NULL DEFAULT 0,
    FailureCount INTEGER NOT NULL DEFAULT 0,
    ErrorDetails TEXT
);
```

| Column | Description |
|--------|-------------|
| `Id` | Auto-incrementing primary key |
| `StartedAt` | When the pipeline run began |
| `CompletedAt` | When the run finished (null if still running or crashed) |
| `TotalSources` | Number of roaster configs processed |
| `SuccessCount` | Roasters fetched successfully |
| `FailureCount` | Roasters that errored |
| `ErrorDetails` | Concatenated error messages for failed roasters |

## Indexes

```sql
CREATE INDEX IF NOT EXISTS IX_Products_RoasterId ON Products(RoasterId);
CREATE INDEX IF NOT EXISTS IX_PriceSnapshots_ProductId ON PriceSnapshots(ProductId);
CREATE INDEX IF NOT EXISTS IX_PriceSnapshots_FetchedAt ON PriceSnapshots(FetchedAt);
CREATE UNIQUE INDEX IF NOT EXISTS IX_Products_RoasterId_ExternalId ON Products(RoasterId, ExternalId);
```

| Index | Purpose |
|-------|---------|
| `IX_Products_RoasterId` | Fast lookup of all products for a roaster |
| `IX_PriceSnapshots_ProductId` | Fast price history queries for a product |
| `IX_PriceSnapshots_FetchedAt` | Time-range queries across all snapshots |
| `IX_Products_RoasterId_ExternalId` | Enforces uniqueness and speeds up upserts |

## Relationships

```
Roasters (1) ──── (N) Products (1) ──── (N) PriceSnapshots
```

- A **Roaster** has many **Products**
- A **Product** has many **PriceSnapshots** (one per fetch where it appears)
- **FetchRuns** are standalone audit records, not linked to specific products

## Migrations

The `MigrationRunner` applies schema changes on every pipeline startup:

1. Enables WAL (Write-Ahead Logging) mode for better concurrent read performance
2. Creates a `_Migrations` tracking table if it doesn't exist
3. Reads `migrations.sql` from embedded resources
4. Splits the file into individual migrations by `-- Migration:` comments
5. Applies only migrations not yet recorded in `_Migrations`
6. Each migration runs in a transaction

Migrations are idempotent (`CREATE TABLE IF NOT EXISTS`, `CREATE INDEX IF NOT EXISTS`) so they're safe to re-run.

## SQLite Conventions

- **Dates** are stored as ISO 8601 text (e.g., `2026-03-22T14:30:00`) using SQLite's `datetime('now')` function
- **Booleans** are stored as integers: `1` = true, `0` = false
- **WAL mode** is enabled for better read concurrency (important when the dashboard reads while the pipeline writes)
- **Foreign keys** are declared in DDL but note that SQLite requires `PRAGMA foreign_keys = ON` to enforce them

## Useful Queries

### List all products for a roaster

```sql
SELECT p.Name, p.IsAvailable, p.ProductUrl
FROM Products p
JOIN Roasters r ON r.Id = p.RoasterId
WHERE r.Slug = 'pilot-coffee'
ORDER BY p.Name;
```

### Current cheapest coffees per 100g

```sql
SELECT r.Name AS Roaster, p.Name AS Product, ps.PricePer100g, ps.WeightGrams
FROM PriceSnapshots ps
JOIN Products p ON p.Id = ps.ProductId
JOIN Roasters r ON r.Id = p.RoasterId
WHERE p.IsAvailable = 1
  AND ps.Id = (SELECT MAX(ps2.Id) FROM PriceSnapshots ps2 WHERE ps2.ProductId = p.Id)
ORDER BY ps.PricePer100g ASC
LIMIT 10;
```

### Price history for a specific product

```sql
SELECT ps.PriceCAD, ps.PricePer100g, ps.WeightGrams, ps.FetchedAt
FROM PriceSnapshots ps
JOIN Products p ON p.Id = ps.ProductId
WHERE p.Name LIKE '%Ethiopia%'
ORDER BY ps.FetchedAt;
```

### Recent pipeline runs

```sql
SELECT Id, StartedAt, CompletedAt, SuccessCount, FailureCount, ErrorDetails
FROM FetchRuns
ORDER BY StartedAt DESC
LIMIT 5;
```

### Products that have changed price

```sql
SELECT p.Name, ps1.PriceCAD AS OldPrice, ps2.PriceCAD AS NewPrice,
       ps2.FetchedAt AS ChangedAt
FROM PriceSnapshots ps1
JOIN PriceSnapshots ps2 ON ps1.ProductId = ps2.ProductId
JOIN Products p ON p.Id = ps1.ProductId
WHERE ps2.Id = ps1.Id + 1
  AND ps1.PriceCAD != ps2.PriceCAD
ORDER BY ps2.FetchedAt DESC;
```
