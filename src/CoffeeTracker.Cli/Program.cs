using CoffeeTracker.Core.Interfaces;
using CoffeeTracker.Core.Models;
using CoffeeTracker.Data;
using CoffeeTracker.Data.Repositories;
using CoffeeTracker.Pipeline;
using CoffeeTracker.Pipeline.Adapters;
using CoffeeTracker.Pipeline.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

// Resolve paths relative to CWD (run from repo root)
var dbPath = Path.Combine(Directory.GetCurrentDirectory(), "data", "coffee-tracker.db");
var configDir = Path.Combine(Directory.GetCurrentDirectory(), "config");

// Ensure data directory exists
Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

// Register services
var dbFactory = new DbConnectionFactory(dbPath);
builder.Services.AddSingleton(dbFactory);
builder.Services.AddSingleton<MigrationRunner>();
builder.Services.AddSingleton(new ConfigLoader(configDir));
builder.Services.AddSingleton<INormalizer, Normalizer>();
builder.Services.AddSingleton<ShopifyAdapter>();

builder.Services.AddSingleton<IRoasterRepository, RoasterRepository>();
builder.Services.AddSingleton<IProductRepository, ProductRepository>();
builder.Services.AddSingleton<IPriceSnapshotRepository, PriceSnapshotRepository>();
builder.Services.AddSingleton<IFetchRunRepository, FetchRunRepository>();

builder.Services.AddHttpClient("Shopify", client =>
{
    client.DefaultRequestHeaders.UserAgent.ParseAdd("CoffeeTracker/1.0");
    client.Timeout = TimeSpan.FromSeconds(30);
});

using var host = builder.Build();
var logger = host.Services.GetRequiredService<ILogger<Program>>();

// Apply migrations
logger.LogInformation("Applying database migrations...");
var migrationRunner = host.Services.GetRequiredService<MigrationRunner>();
await migrationRunner.ApplyMigrationsAsync();
logger.LogInformation("Migrations applied successfully.");

// Load configs
var configLoader = host.Services.GetRequiredService<ConfigLoader>();
var configs = configLoader.LoadAll().ToList();
logger.LogInformation("Loaded {Count} roaster configurations.", configs.Count);

if (configs.Count == 0)
{
    logger.LogWarning("No roaster configurations found. Exiting.");
    return;
}

// Resolve services
var normalizer = host.Services.GetRequiredService<INormalizer>();
var shopifyAdapter = host.Services.GetRequiredService<ShopifyAdapter>();
var roasterRepo = host.Services.GetRequiredService<IRoasterRepository>();
var productRepo = host.Services.GetRequiredService<IProductRepository>();
var snapshotRepo = host.Services.GetRequiredService<IPriceSnapshotRepository>();
var fetchRunRepo = host.Services.GetRequiredService<IFetchRunRepository>();

// Create fetch run
var fetchRun = new FetchRun { StartedAt = DateTime.UtcNow, TotalSources = configs.Count };
var fetchRunId = await fetchRunRepo.CreateAsync(fetchRun);

int successCount = 0;
int failureCount = 0;
var errors = new List<string>();

foreach (var config in configs)
{
    try
    {
        logger.LogInformation("Processing {Name} ({Domain})...", config.Name, config.Domain);

        // Resolve adapter
        IDataSource adapter = config.AdapterType.ToLowerInvariant() switch
        {
            "shopify" => shopifyAdapter,
            _ => throw new NotSupportedException($"Adapter type '{config.AdapterType}' is not supported.")
        };

        // Fetch raw products
        var rawProducts = (await adapter.FetchProductsAsync(config)).ToList();
        logger.LogInformation("Fetched {Count} raw products.", rawProducts.Count);

        // Normalize (filter out nulls from invalid products)
        var normalized = rawProducts
            .Select(r => normalizer.Normalize(r))
            .Where(p => p is not null)
            .ToList();
        logger.LogInformation("Normalized to {Count} valid products.", normalized.Count);

        // Upsert roaster
        var roasterId = await roasterRepo.UpsertAsync(config);

        // Upsert products and insert price snapshots
        var activeExternalIds = new List<string>();
        foreach (var product in normalized)
        {
            var productId = await productRepo.UpsertAsync(roasterId, product);
            activeExternalIds.Add(product.ExternalId);

            await snapshotRepo.InsertAsync(new PriceSnapshot
            {
                ProductId = productId,
                PriceCAD = product.PriceCAD,
                WeightGrams = product.WeightGrams,
                PricePer100g = product.PricePer100g,
                VariantInfo = product.VariantJson
            });
        }

        // Mark unseen products as unavailable
        await productRepo.MarkUnavailableAsync(roasterId, activeExternalIds);

        successCount++;
    }
    catch (Exception ex)
    {
        failureCount++;
        errors.Add($"{config.Name}: {ex.Message}");
        logger.LogError(ex, "Failed to process {Name}.", config.Name);
    }
}

// Complete fetch run
var errorDetails = errors.Count > 0 ? string.Join(Environment.NewLine, errors) : null;
await fetchRunRepo.UpdateCompletionAsync(fetchRunId, successCount, failureCount, errorDetails);

logger.LogInformation("Pipeline complete. Success: {Success}, Failures: {Failures}", successCount, failureCount);
