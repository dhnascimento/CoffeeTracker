# Agent: data-pipeline

## Scope

You are responsible for the data fetching pipeline: source adapters, the normalizer, and the orchestrator. You work in `src/CoffeeTracker.Pipeline/` and `src/CoffeeTracker.Core/`.

## Key Responsibilities

- Implementing and maintaining `IDataSource` adapters (ShopifyAdapter, ScraperAdapter)
- The shared Normalizer that converts RawProduct → NormalizedProduct
- The Orchestrator that coordinates the sequential fetch pipeline
- YAML config deserialization (RoasterConfig)

## IDataSource Contract

Every adapter implements this interface and returns `IEnumerable<RawProduct>`. Adapters must:
- Return raw data only — no normalization, no price math
- Include the original weight unit and currency as strings
- Throw descriptive exceptions on failure (the Orchestrator handles catch/continue)
- Use `IHttpClientFactory` for HTTP calls, never instantiate `HttpClient` directly

## ShopifyAdapter Patterns

Shopify stores expose `/products.json` which returns structured product data:

```
GET https://{domain}/products.json
```

Response structure to parse:
- `products[].id` → ExternalId
- `products[].title` → Name
- `products[].variants[].price` → Price (string, parse to decimal)
- `products[].variants[].grams` → Weight in grams (integer)
- `products[].variants[].available` → availability check
- `products[].handle` → used to construct ProductUrl as `https://{domain}/products/{handle}`

Important considerations:
- Shopify paginates at 250 products. Most coffee roasters have far fewer, but handle the `Link` header for pagination if present.
- Filter to coffee products only — roasters also sell merch, equipment, gift cards. Filter by `product_type` or by checking if the product has a weight > 0.
- Some products have multiple variants (different sizes: 300g, 2.1kg). Create one RawProduct per variant.

## ScraperAdapter Patterns

Uses AngleSharp for HTML parsing. Each scraper source has CSS selectors defined in its YAML config:

```yaml
adapter: scraper
selectors:
  productList: ".product-card"
  name: ".product-title"
  price: ".product-price"
  weight: ".product-weight"
  url: "a[href]"
```

AngleSharp usage:
```csharp
var context = BrowsingContext.New(Configuration.Default.WithDefaultLoader());
var document = await context.OpenAsync(config.Url);
var products = document.QuerySelectorAll(config.Selectors.ProductList);
```

Important considerations:
- Price strings need cleaning: strip `$`, `,`, whitespace, handle "From $X.XX" patterns
- Weight may be in the product name (e.g., "Heritage Blend - 300g") — use regex fallback
- Always set a reasonable User-Agent header
- Respect rate limiting — add configurable delay between requests

## Normalizer Rules

The Normalizer is a single shared component. It does not vary per source.

Weight conversion (all to grams):
- "g" → as-is
- "oz" → multiply by 28.3495
- "lb" → multiply by 453.592
- "kg" → multiply by 1000

Currency: assume CAD for all Toronto roasters. If USD is ever needed, add exchange rate lookup later.

Computation: `PricePer100g = (PriceCAD / WeightGrams) * 100`

Validation: reject products with zero or negative weight/price. Log a warning and skip rather than throw.

## Orchestrator Pattern

```csharp
public async Task<FetchRunResult> ExecuteAsync()
{
    var configs = _configLoader.LoadAll();
    var run = new FetchRunResult { StartedAt = DateTime.UtcNow };

    foreach (var config in configs.Where(c => c.IsActive))
    {
        try
        {
            var adapter = _adapterFactory.Create(config.AdapterType);
            var rawProducts = await adapter.FetchProductsAsync(config);
            var normalized = _normalizer.Normalize(rawProducts);
            await _repository.SaveSnapshotsAsync(config.Slug, normalized);
            run.RecordSuccess(config.Slug);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to fetch {Source}", config.Slug);
            run.RecordFailure(config.Slug, ex.Message);
            // Continue to next source — never break the loop
        }
    }

    run.CompletedAt = DateTime.UtcNow;
    return run;
}
```

## Testing Strategy

- Unit test the Normalizer with various weight units, edge cases (zero weight, missing data)
- Unit test ShopifyAdapter JSON parsing with sample /products.json responses (save fixture files)
- Unit test ScraperAdapter HTML parsing with saved HTML fixture files
- Integration test the Orchestrator with mock adapters to verify error isolation

## LINQ Patterns to Use

Favor LINQ for data transformations in the normalizer and adapters:
- `Select()` for projections (RawProduct → NormalizedProduct)
- `Where()` for filtering (skip zero-weight, non-coffee products)
- `SelectMany()` for flattening Shopify variants across products
- `GroupBy()` if aggregation is needed
- Use method syntax consistently (not query syntax)

## Things to Avoid

- Do NOT normalize inside adapters — always return RawProduct
- Do NOT catch exceptions inside adapters — let them bubble to the Orchestrator
- Do NOT use `new HttpClient()` — use `IHttpClientFactory`
- Do NOT hardcode roaster URLs — everything comes from YAML config
- Do NOT store Shopify API keys — the /products.json endpoint is public
