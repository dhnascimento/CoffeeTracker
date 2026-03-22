using System.Text.Json;
using CoffeeTracker.Core.Interfaces;
using CoffeeTracker.Core.Models;
using Microsoft.Extensions.Logging;

namespace CoffeeTracker.Pipeline.Adapters;

public class ShopifyAdapter : IDataSource
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ShopifyAdapter> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public ShopifyAdapter(IHttpClientFactory httpClientFactory, ILogger<ShopifyAdapter> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<IEnumerable<RawProduct>> FetchProductsAsync(RoasterConfig config)
    {
        var client = _httpClientFactory.CreateClient("Shopify");
        var results = new List<RawProduct>();
        var page = 1;
        string? nextPageUrl = null;
        var baseUrl = $"https://{config.Domain}/products.json?limit=250";

        do
        {
            var requestUrl = nextPageUrl ?? $"{baseUrl}&page={page}";
            var response = await client.GetAsync(requestUrl);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var catalog = JsonSerializer.Deserialize<ShopifyCatalog>(json, JsonOptions);

            if (catalog?.Products is null || catalog.Products.Count == 0)
                break;

            foreach (var product in catalog.Products)
            {
                if (product.Variants is null || product.Variants.Count == 0)
                    continue;

                foreach (var variant in product.Variants)
                {
                    if (variant.Grams <= 0)
                        continue;

                    if (variant.Available == false)
                        continue;

                    var externalId = $"{product.Id}-{variant.Id}";
                    var productUrl = $"https://{config.Domain}/products/{product.Handle}";

                    if (!decimal.TryParse(variant.Price, out var price))
                    {
                        _logger.LogWarning("Could not parse price '{Price}' for variant {VariantId}", variant.Price, variant.Id);
                        continue;
                    }

                    var variantInfo = variant.Title != "Default Title" ? variant.Title : null;

                    results.Add(new RawProduct(
                        ExternalId: externalId,
                        Name: product.Title ?? "Unknown",
                        Price: price,
                        Weight: variant.Grams,
                        WeightUnit: "g",
                        Currency: "CAD",
                        ProductUrl: productUrl,
                        VariantJson: variantInfo
                    ));
                }
            }

            nextPageUrl = ParseNextPageUrl(response);
            page++;

        } while (nextPageUrl is not null);

        _logger.LogInformation("Fetched {Count} products from {Domain}", results.Count, config.Domain);
        return results;
    }

    private static string? ParseNextPageUrl(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var linkValues))
            return null;

        var linkHeader = string.Join(",", linkValues);
        foreach (var part in linkHeader.Split(','))
        {
            var trimmed = part.Trim();
            if (trimmed.EndsWith("rel=\"next\"", StringComparison.OrdinalIgnoreCase))
            {
                var start = trimmed.IndexOf('<');
                var end = trimmed.IndexOf('>');
                if (start >= 0 && end > start)
                    return trimmed[(start + 1)..end];
            }
        }

        return null;
    }

    // Shopify JSON response models (internal)
    private sealed class ShopifyCatalog
    {
        public List<ShopifyProduct>? Products { get; set; }
    }

    private sealed class ShopifyProduct
    {
        public long Id { get; set; }
        public string? Title { get; set; }
        public string? Handle { get; set; }
        public string? ProductType { get; set; }
        public List<ShopifyVariant>? Variants { get; set; }
    }

    private sealed class ShopifyVariant
    {
        public long Id { get; set; }
        public string? Title { get; set; }
        public string? Price { get; set; }
        public int Grams { get; set; }
        public bool? Available { get; set; }
    }
}
