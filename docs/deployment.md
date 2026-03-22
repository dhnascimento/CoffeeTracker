# Deployment

## Overview

CoffeeTracker is designed to run as a Docker container on a home Ubuntu server. The pipeline runs on a cron schedule to fetch prices periodically, and the Blazor dashboard runs as a persistent web server.

> **Note:** The Docker and docker-compose files are not yet created. This documents the planned deployment model.

## Prerequisites

- Docker and Docker Compose installed on the host
- Network access to roaster websites (Shopify API endpoints)

## Dockerfile

The planned Dockerfile uses a multi-stage build:

```dockerfile
# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/CoffeeTracker.Cli/CoffeeTracker.Cli.csproj -c Release -o /app/cli
# RUN dotnet publish src/CoffeeTracker.Web/CoffeeTracker.Web.csproj -c Release -o /app/web

# Runtime stage
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/cli ./cli
# COPY --from=build /app/web ./web
```

## docker-compose.yml

```yaml
services:
  coffee-tracker:
    build:
      context: .
      dockerfile: docker/Dockerfile
    volumes:
      - ./data:/app/data          # SQLite database persistence
      - ./config:/app/config      # Roaster YAML configs
    restart: unless-stopped
```

## Running the Pipeline

### Manual execution

```bash
# Run a one-off fetch
docker exec coffee-tracker dotnet cli/CoffeeTracker.Cli.dll
```

### Without Docker

```bash
dotnet run --project src/CoffeeTracker.Cli
```

## Scheduling with Cron

Set up a crontab entry on the host to run the pipeline on a schedule:

```bash
# Edit crontab
crontab -e

# Fetch prices every 6 hours
0 */6 * * * docker exec coffee-tracker dotnet /app/cli/CoffeeTracker.Cli.dll >> /var/log/coffee-tracker.log 2>&1

# Or daily at 8 AM
0 8 * * * docker exec coffee-tracker dotnet /app/cli/CoffeeTracker.Cli.dll >> /var/log/coffee-tracker.log 2>&1
```

## Data Persistence

The SQLite database file lives at `data/coffee-tracker.db` inside the project directory. When running in Docker, this is mapped via a volume mount to persist data across container restarts.

**Important:** Never mount the database file itself — mount the `data/` directory. SQLite uses WAL mode, which creates companion files (`coffee-tracker.db-wal`, `coffee-tracker.db-shm`) that must be in the same directory.

## Configuration Mounting

Roaster YAML configs are mounted from `config/` on the host into the container. This lets you add, edit, or remove roasters without rebuilding the image:

```bash
# Add a new roaster on the host
vim config/roasters/new-roaster.yaml

# Next pipeline run will pick it up automatically
```

## Monitoring

### Check pipeline health

Query the `FetchRuns` table to see recent pipeline executions:

```bash
sqlite3 data/coffee-tracker.db "
  SELECT StartedAt, CompletedAt, SuccessCount, FailureCount
  FROM FetchRuns
  ORDER BY StartedAt DESC
  LIMIT 5;
"
```

### Signs of trouble

- `CompletedAt` is NULL — pipeline crashed or is still running
- `FailureCount > 0` — check `ErrorDetails` for the specific error
- No recent rows — cron may not be running

### Logs

Pipeline output goes to stdout/stderr. When running via cron, redirect to a log file or use Docker logging:

```bash
# View Docker logs
docker logs coffee-tracker --tail 50

# View cron log
tail -50 /var/log/coffee-tracker.log
```

## Telegram Notifications (Planned)

The notification system will send Telegram messages for:
- Pipeline failures (roaster fetch errors)
- Significant price changes (anomaly detection)
- New products appearing or existing products disappearing

Configuration will use environment variables:

```yaml
# docker-compose.yml (planned)
environment:
  - TELEGRAM_BOT_TOKEN=your-bot-token
  - TELEGRAM_CHAT_ID=your-chat-id
```
