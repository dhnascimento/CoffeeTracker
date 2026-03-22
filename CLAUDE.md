# Toronto Coffee Bean Price Tracker

## Project Overview

A .NET/C# application that aggregates, normalizes, and compares specialty coffee bean prices from Toronto roasters. Deployed as a Docker container on a home Ubuntu server.

## Architecture

- **Style**: Modular monolith with pipeline data flow
- **Pipeline**: Config → Fetch → Normalize → Persist → Evaluate → Notify
- **Presentation**: Blazor Server dashboard (reads from DB independently of pipeline)

## Tech Stack

- **Runtime**: .NET 8 (C#)
- **Data Access**: Dapper + SQLite (Microsoft.Data.Sqlite)
- **HTTP/Scraping**: HttpClient + AngleSharp
- **Configuration**: YAML (YamlDotNet)
- **Notifications**: Telegram Bot API
- **Presentation**: Blazor Server
- **Deployment**: Docker on Ubuntu home server, cron-triggered fetches

## Solution Structure

```
CoffeeTracker/
├── src/
│   ├── CoffeeTracker.Core/           # Interfaces, models, shared types
│   │   ├── Interfaces/
│   │   │   ├── IDataSource.cs         # Source adapter contract
│   │   │   ├── INormalizer.cs
│   │   │   ├── INotificationService.cs
│   │   │   └── IProductRepository.cs
│   │   ├── Models/
│   │   │   ├── RawProduct.cs          # Adapter output (pre-normalization)
│   │   │   ├── NormalizedProduct.cs   # Normalizer output
│   │   │   ├── Roaster.cs
│   │   │   ├── Product.cs
│   │   │   ├── PriceSnapshot.cs
│   │   │   ├── FetchRun.cs
│   │   │   └── RoasterConfig.cs       # YAML deserialization target
│   │   └── Enums/
│   │       └── AdapterType.cs
│   ├── CoffeeTracker.Pipeline/        # Orchestrator, adapters, normalizer
│   │   ├── Orchestrator.cs
│   │   ├── Normalizer.cs
│   │   ├── Adapters/
│   │   │   ├── ShopifyAdapter.cs
│   │   │   └── ScraperAdapter.cs
│   │   └── Configuration/
│   │       └── ConfigLoader.cs
│   ├── CoffeeTracker.Data/            # Dapper repositories, schema
│   │   ├── Repositories/
│   │   │   ├── RoasterRepository.cs
│   │   │   ├── ProductRepository.cs
│   │   │   ├── PriceSnapshotRepository.cs
│   │   │   └── FetchRunRepository.cs
│   │   ├── Schema/
│   │   │   └── migrations.sql
│   │   └── DbConnectionFactory.cs
│   ├── CoffeeTracker.Notifications/   # Telegram bot, anomaly detection
│   │   ├── AnomalyDetector.cs
│   │   └── TelegramNotifier.cs
│   ├── CoffeeTracker.Web/             # Blazor Server dashboard
│   │   ├── Pages/
│   │   ├── Components/
│   │   ├── Services/
│   │   └── Program.cs
│   └── CoffeeTracker.Cli/             # CLI entry point for pipeline
│       └── Program.cs
├── config/
│   └── roasters/                      # Per-roaster YAML configs
│       ├── pilot-coffee.yaml
│       ├── propeller-coffee.yaml
│       ├── ethica-coffee.yaml
│       ├── demello-coffee.yaml
│       ├── subtext-coffee.yaml
│       └── hatch-coffee.yaml
├── tests/
│   ├── CoffeeTracker.Pipeline.Tests/
│   └── CoffeeTracker.Data.Tests/
├── docker/
│   ├── Dockerfile
│   └── docker-compose.yml
├── data/                              # SQLite database file location
├── .claude/
│   └── agents/                        # Specialized agent skill files
│       ├── data-pipeline.md
│       ├── data-access.md
│       ├── ui.md
│       └── infra.md
└── CLAUDE.md                          # This file
```

## Key Interfaces

```csharp
// The core adapter contract - all sources implement this
public interface IDataSource
{
    Task<IEnumerable<RawProduct>> FetchProductsAsync(RoasterConfig config);
}

// Raw product coming out of an adapter (pre-normalization)
public record RawProduct(
    string ExternalId,
    string Name,
    decimal Price,
    decimal Weight,
    string WeightUnit,    // "g", "oz", "lb", "kg"
    string Currency,      // "CAD", "USD"
    string? ProductUrl,
    string? VariantJson
);

// After normalization
public record NormalizedProduct(
    string ExternalId,
    string Name,
    decimal PriceCAD,
    decimal WeightGrams,
    decimal PricePer100g,
    string? ProductUrl,
    string? VariantJson
);
```

## Architectural Rules

1. **Adapters never normalize** — they return RawProduct; the Normalizer handles unit conversion
2. **One source failing never stops the pipeline** — each source is wrapped in try/catch in the Orchestrator
3. **PriceSnapshots are immutable** — insert only, never update or delete
4. **Config drives behavior** — adding a new roaster should require only a new YAML file
5. **Notify on anomaly, log on success** — Telegram is for failures and noteworthy changes only
6. **No EF Core** — use Dapper with explicit SQL for all data access
7. **No JavaScript build tooling** — Blazor Server handles all UI interactivity

## Agent Specialization

This project uses four specialized Claude Code agents (in `.claude/agents/`):
- **data-pipeline**: Adapters, normalizer, orchestrator
- **data-access**: Dapper repositories, SQLite schema, migrations
- **ui**: Blazor Server dashboard components and pages
- **infra**: Docker, cron, Telegram, YAML config, logging

When working on a specific domain, load the corresponding agent for focused, domain-specific guidance.

## Common Commands

```bash
# Run the fetch pipeline manually
dotnet run --project src/CoffeeTracker.Cli

# Run the Blazor dashboard
dotnet run --project src/CoffeeTracker.Web

# Run tests
dotnet test

# Docker build
docker build -f docker/Dockerfile -t coffee-tracker .

# Docker run (pipeline)
docker exec coffee-tracker dotnet CoffeeTracker.Cli.dll
```
