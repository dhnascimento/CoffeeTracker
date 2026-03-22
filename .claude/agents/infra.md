# Agent: infra

## Scope

You are responsible for deployment infrastructure, configuration loading, notifications, and logging. You work across `docker/`, `config/`, `src/CoffeeTracker.Notifications/`, and build/deployment configuration.

## Key Responsibilities

- Dockerfile and docker-compose configuration
- YAML configuration loading (YamlDotNet)
- Telegram Bot API notification service
- Anomaly detection logic
- Cron job setup on the host
- Logging configuration (Serilog or built-in ILogger)

## YAML Configuration

Each roaster has a YAML config file in `config/roasters/`. Use YamlDotNet for deserialization.

### Shopify roaster config
```yaml
name: "Pilot Coffee"
slug: "pilot-coffee"
domain: "pilotcoffeeroasters.com"
adapter: "shopify"
is_active: true
shopify:
  # Optional: filter products by type to exclude merch/equipment
  product_type_filter: null
  # Optional: exclude products matching these title patterns
  exclude_patterns:
    - "Gift Card"
    - "Subscription"
```

### Scraper roaster config
```yaml
name: "Hatch Coffee"
slug: "hatch-coffee"
domain: "hatchcrafted.com"
adapter: "scraper"
is_active: true
scraper:
  url: "https://hatchcrafted.com/shop"
  selectors:
    product_list: ".product-card"
    name: ".product-title"
    price: ".product-price"
    weight: ".product-weight"
    link: "a"
  # Delay between page requests in milliseconds
  request_delay_ms: 1000
  user_agent: "CoffeeTracker/1.0"
```

### Config loader
```csharp
public class ConfigLoader
{
    private readonly string _configDirectory;
    private readonly IDeserializer _deserializer;

    public ConfigLoader(string configDirectory)
    {
        _configDirectory = configDirectory;
        _deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .Build();
    }

    public IEnumerable<RoasterConfig> LoadAll()
    {
        return Directory.GetFiles(_configDirectory, "*.yaml")
            .Select(file =>
            {
                var yaml = File.ReadAllText(file);
                return _deserializer.Deserialize<RoasterConfig>(yaml);
            })
            .ToList();
    }
}
```

## Telegram Bot Notifications

### Bot Setup
1. Create a bot via @BotFather on Telegram
2. Get the bot token
3. Get your chat ID (message the bot, then call `getUpdates`)
4. Store token and chat ID in environment variables (not in config files)

### Environment Variables
```
TELEGRAM_BOT_TOKEN=your_bot_token
TELEGRAM_CHAT_ID=your_chat_id
PRICE_CHANGE_THRESHOLD=30  # percentage
```

### Notification Service
```csharp
public class TelegramNotifier : INotificationService
{
    private readonly HttpClient _httpClient;
    private readonly string _botToken;
    private readonly string _chatId;

    public async Task SendMessageAsync(string message)
    {
        var url = $"https://api.telegram.org/bot{_botToken}/sendMessage";
        var payload = new
        {
            chat_id = _chatId,
            text = message,
            parse_mode = "Markdown"
        };

        var json = JsonSerializer.Serialize(payload);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        await _httpClient.PostAsync(url, content);
    }
}
```

### Message Formatting
Format Telegram messages with Markdown for readability:

```
☕ *Coffee Tracker Run Complete*
📅 2026-03-22 08:00 UTC
✅ 5/6 sources succeeded
❌ 1 source failed

*Failures:*
• hatch-coffee: HTTP 503 - Service Unavailable

*Price Changes (>30%):*
• Pilot Heritage Blend: $5.67 → $4.25/100g (↓25%)

*New Products:*
• De Mello: Colombia Castellon ($7.20/100g)
```

## Anomaly Detection

The `AnomalyDetector` evaluates results after each pipeline run:

```csharp
public class AnomalyDetector
{
    private readonly decimal _priceChangeThreshold; // e.g., 0.30 for 30%

    public AnomalyReport Evaluate(
        IEnumerable<NormalizedProduct> current,
        IEnumerable<PriceSnapshot> previous)
    {
        var report = new AnomalyReport();

        // 1. Price changes beyond threshold
        // 2. New products (in current but not in previous)
        // 3. Disappeared products (in previous but not in current)
        // 4. Source failures (from FetchRunResult)

        return report;
    }
}
```

Trigger Telegram notification only when `report.HasAnomalies` is true.

## Docker Configuration

### Dockerfile (multi-stage build)
```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/CoffeeTracker.Web/CoffeeTracker.Web.csproj \
    -c Release -o /app/publish
RUN dotnet publish src/CoffeeTracker.Cli/CoffeeTracker.Cli.csproj \
    -c Release -o /app/publish-cli

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app

# Copy both the web app and CLI
COPY --from=build /app/publish .
COPY --from=build /app/publish-cli ./cli/
COPY config/ ./config/

# Create data directory for SQLite
RUN mkdir -p /app/data

# Expose Blazor Server port
EXPOSE 8080

# Default entrypoint is the web dashboard
ENTRYPOINT ["dotnet", "CoffeeTracker.Web.dll"]
```

### docker-compose.yml
```yaml
version: "3.8"
services:
  coffee-tracker:
    build:
      context: .
      dockerfile: docker/Dockerfile
    container_name: coffee-tracker
    restart: unless-stopped
    ports:
      - "8085:8080"
    volumes:
      - ./data:/app/data        # Persist SQLite database
      - ./config:/app/config    # Config files (editable on host)
    environment:
      - TELEGRAM_BOT_TOKEN=${TELEGRAM_BOT_TOKEN}
      - TELEGRAM_CHAT_ID=${TELEGRAM_CHAT_ID}
      - PRICE_CHANGE_THRESHOLD=30
```

### Cron job on host
```bash
# /etc/cron.d/coffee-tracker
# Run fetch pipeline every Sunday at 8:00 AM ET
0 12 * * 0 root docker exec coffee-tracker dotnet /app/cli/CoffeeTracker.Cli.dll >> /var/log/coffee-tracker.log 2>&1
```

The cron runs weekly (Sunday), matching the expectation that bean prices and offerings change infrequently.

## Logging

Use `ILogger<T>` throughout. Configure Serilog for structured logging to file:

```csharp
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("logs/coffee-tracker-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30)
    .CreateLogger();
```

Log levels:
- **Information**: Pipeline start/complete, per-source success, product counts
- **Warning**: Skipped products (zero weight, unparseable price), missing selectors
- **Error**: Source fetch failures, database errors, Telegram send failures

## Nginx Proxy Manager

Add an entry in NPM to expose the dashboard on the local network:

- **Domain**: `coffee.barbot` (using existing .barbot local DNS convention)
- **Forward Hostname/IP**: `coffee-tracker` (Docker container name)
- **Forward Port**: `8080`
- **Scheme**: `http`

## Things to Avoid

- Do NOT store Telegram tokens in YAML config files — use environment variables
- Do NOT send Telegram messages on every successful run — anomaly-only
- Do NOT use `latest` tag for Docker base images — pin to specific versions
- Do NOT mount the SQLite database as a bind mount to a tmpfs — data must persist
- Do NOT schedule cron more frequently than weekly unless there is a reason
- Do NOT log sensitive information (tokens, API keys)
