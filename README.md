# Toronto Coffee Bean Price Tracker

Track and compare specialty coffee bean prices from Toronto roasters. The pipeline fetches product data from roaster websites, normalizes prices to a standard per-100g metric, and stores historical snapshots in SQLite for trend analysis.

## Features

- **Shopify API integration** — automatically pulls products and variants from Shopify-powered roaster stores
- **Price normalization** — converts any weight unit (g, oz, lb, kg) to a consistent price-per-100g in CAD
- **Historical price tracking** — immutable price snapshots let you spot trends and drops over time
- **Config-driven roasters** — add a new roaster with a single YAML file, no code changes required
- **Pipeline resilience** — one roaster failing never stops the rest of the pipeline
- **Blazor Server dashboard** — web UI for browsing and comparing prices (planned)
- **Telegram alerts** — notifications for price anomalies (planned)

## Quick Start

**Prerequisites:** [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```bash
# Clone and build
git clone <repo-url> && cd CoffeeTracker
dotnet build

# Run the price-fetching pipeline
dotnet run --project src/CoffeeTracker.Cli
```

Expected output:

```
[INF] Applying database migrations...
[INF] Loaded 1 roaster configuration(s)
[INF] Fetching products for Pilot Coffee Roasters (shopify)...
[INF] Fetched 24 products from Pilot Coffee Roasters
[INF] Normalized 24 products (0 skipped)
[INF] Pipeline complete: 1 succeeded, 0 failed
```

The pipeline creates a SQLite database at `data/coffee-tracker.db` with all fetched products and price snapshots.

## Project Structure

```
src/
├── CoffeeTracker.Core/       # Interfaces, models, enums (zero dependencies)
├── CoffeeTracker.Data/       # Dapper repositories, SQLite schema & migrations
├── CoffeeTracker.Pipeline/   # Adapters (Shopify, Scraper), Normalizer, ConfigLoader
├── CoffeeTracker.Cli/        # CLI entry point — wires DI and runs the pipeline
├── CoffeeTracker.Web/        # Blazor Server dashboard (planned)
└── CoffeeTracker.Notifications/  # Telegram alerts, anomaly detection (planned)
```

## Architecture at a Glance

The system follows a pipeline data flow pattern:

```
Config → Fetch → Normalize → Persist → Evaluate → Notify
```

Each roaster has a YAML config file that selects an adapter (Shopify API or HTML scraper). The adapter fetches raw product data, the normalizer converts it to a standard format, and repositories persist it to SQLite. See [docs/architecture.md](docs/architecture.md) for the full design.

## Documentation

| Document | Description |
|----------|-------------|
| [Architecture](docs/architecture.md) | Pipeline design, data flow, interfaces, design decisions |
| [Configuration](docs/configuration.md) | Roaster YAML format, how to add new roasters |
| [Database](docs/database.md) | Schema reference, migrations, example queries |
| [Deployment](docs/deployment.md) | Docker setup, cron scheduling, production config |
| [Development](docs/development.md) | Dev setup, building, testing, code conventions |

## Tech Stack

- **.NET 8** (C#) — runtime and framework
- **Dapper** — lightweight data access (no EF Core)
- **SQLite** — embedded database via Microsoft.Data.Sqlite
- **AngleSharp** — HTML parsing for scraper adapter (planned)
- **YamlDotNet** — roaster configuration files
- **Blazor Server** — dashboard UI (planned)
- **Docker** — containerized deployment on home server

## License

TBD
