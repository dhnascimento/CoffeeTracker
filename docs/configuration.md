# Configuration

## Overview

CoffeeTracker uses a config-driven design. Each roaster is defined by a single YAML file in `config/roasters/`. The pipeline reads all YAML files in that directory on every run — adding a new roaster is as simple as dropping in a new file.

## YAML Format Reference

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `name` | string | Yes | Display name of the roaster |
| `slug` | string | Yes | URL-safe identifier (used as DB key) |
| `domain` | string | Yes | Roaster's website domain (e.g., `www.pilotcoffeeroasters.com`) |
| `adapter_type` | string | Yes | `shopify` or `scraper` — determines how products are fetched |
| `collection_url` | string | Scraper only | URL of the product listing page to scrape |
| `product_selector` | string | Scraper only | CSS selector for individual product elements |
| `name_selector` | string | Scraper only | CSS selector for the product name within a product element |
| `price_selector` | string | Scraper only | CSS selector for the price within a product element |
| `weight_selector` | string | Scraper only | CSS selector for the weight within a product element |

YAML property names use `snake_case` — they are automatically mapped to PascalCase C# properties by YamlDotNet's `UnderscoredNamingConvention`.

## Shopify Roaster Example

Most Toronto specialty roasters use Shopify. These configs are minimal — the adapter knows how to pull products from the Shopify API using just the domain.

```yaml
# config/roasters/pilot-coffee.yaml
name: Pilot Coffee Roasters
slug: pilot-coffee
domain: www.pilotcoffeeroasters.com
adapter_type: shopify
```

That's it. The `ShopifyAdapter` constructs the API URL (`https://{domain}/products.json`), handles pagination, extracts variants, and returns raw product data. No selectors or extra config needed.

## Scraper Roaster Example

For roasters not on Shopify, the scraper adapter uses CSS selectors to extract product data from HTML. These configs require additional fields to tell the scraper where to find data on the page.

```yaml
# config/roasters/example-non-shopify.yaml
name: Example Roasters
slug: example-roasters
domain: www.example-roasters.com
adapter_type: scraper
collection_url: https://www.example-roasters.com/collections/coffee
product_selector: ".product-card"
name_selector: ".product-card__title"
price_selector: ".product-card__price"
weight_selector: ".product-card__weight"
```

> **Note:** The scraper adapter is planned but not yet implemented.

## Adding a New Roaster

### Step 1: Identify the adapter type

Visit the roaster's website and check if it's a Shopify store. Quick ways to tell:
- Try visiting `https://domain/products.json` — if you get JSON back, it's Shopify
- Check the page source for `Shopify.` in script tags

### Step 2: Create the YAML config

Create a new file in `config/roasters/` named `{slug}.yaml`:

```bash
# For a Shopify store:
cat > config/roasters/subtext-coffee.yaml << 'EOF'
name: Subtext Coffee Roasters
slug: subtext-coffee
domain: www.subtextcoffee.com
adapter_type: shopify
EOF
```

### Step 3: Run the pipeline

```bash
dotnet run --project src/CoffeeTracker.Cli
```

The new roaster will be automatically picked up. Check the output for success or errors.

### Step 4: Verify

Check that products were stored:

```bash
sqlite3 data/coffee-tracker.db "
  SELECT p.Name, ps.PricePer100g
  FROM Products p
  JOIN PriceSnapshots ps ON ps.ProductId = p.Id
  JOIN Roasters r ON r.Id = p.RoasterId
  WHERE r.Slug = 'subtext-coffee'
  ORDER BY ps.PricePer100g
  LIMIT 5;
"
```

## Adapter Types

### `shopify`

- Uses the public Shopify `/products.json` API
- Handles pagination via `Link` headers (250 products per page)
- Extracts all available variants with weight > 0
- Weight comes from Shopify's `grams` field (always in grams)
- No extra config fields needed beyond the four required ones

### `scraper`

- Parses HTML using AngleSharp with CSS selectors from the YAML config
- Requires `collection_url` and all four selector fields
- Weight unit must be parsed from the page text
- **Status:** Planned, not yet implemented

## Troubleshooting

**"No products found"** — Verify the domain is correct and the store is accessible. For Shopify stores, test `https://{domain}/products.json` in a browser.

**"NotSupportedException: Unsupported adapter type"** — Check `adapter_type` is exactly `shopify` or `scraper` (lowercase).

**Products appear but PricePer100g is wrong** — The Shopify API reports weight in grams via the `grams` field. If a store has misconfigured variant weights, the calculation will be off. Check the raw data in the `PriceSnapshots` table.

**YAML parse errors** — Ensure proper YAML formatting. Field names must use `snake_case` (e.g., `adapter_type`, not `adapterType`). Unrecognized fields are silently ignored.
