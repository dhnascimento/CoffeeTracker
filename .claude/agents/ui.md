# Agent: ui

## Scope

You are responsible for the Blazor Server dashboard that presents coffee price data to the user. You work in `src/CoffeeTracker.Web/`.

## Key Responsibilities

- Blazor Server pages and components
- Service layer that queries the database for display data
- Data binding, tables, sorting, and charting
- Layout and basic styling (no CSS framework overkill)

## Technology Constraints

- **Blazor Server** — not Blazor WebAssembly
- **No JavaScript build tooling** — no npm, no webpack, no Vite
- **No React/Tailwind** — use plain CSS or a lightweight CSS framework (Bulma is acceptable given familiarity)
- **Desktop-first** — do not optimize for mobile
- **Read-only dashboard** — no CRUD operations from the UI, data comes from the pipeline

## Project Setup

The Blazor Server project should be minimal. Use the default template with authentication stripped out:

```bash
dotnet new blazorserver -o src/CoffeeTracker.Web --no-https
```

Register the data services in `Program.cs`:
```csharp
builder.Services.AddSingleton(new DbConnectionFactory("data/coffee-tracker.db"));
builder.Services.AddScoped<DashboardService>();
```

## Page Structure

### Main Dashboard (`/`)
The primary view showing a sortable comparison table of all available coffee products:

| Roaster | Product | Bag Price | Bag Size | $/100g |
|---------|---------|-----------|----------|--------|

- Default sort: $/100g ascending (best value first)
- Clickable column headers for sort toggling
- Roaster name links to roaster detail page
- Product name links to product detail page (with price history)

### Roaster Detail (`/roaster/{slug}`)
All products from a single roaster with their current prices:
- Roaster name and domain
- Product list with prices
- Last successful fetch timestamp

### Product Detail (`/product/{id}`)
Individual product page with price history:
- Current price and normalized $/100g
- Price history chart (line chart showing $/100g over time)
- Link to product on roaster website

### Source Health (`/health`)
Overview of pipeline status:
- Per-source last fetch time and status (success/fail)
- Recent FetchRun history
- Error messages for failed sources

## Dashboard Service Pattern

Create a service that encapsulates all read queries. This service uses the repositories but shapes data for display:

```csharp
public class DashboardService
{
    private readonly DbConnectionFactory _dbFactory;

    public DashboardService(DbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IEnumerable<ProductPriceRow>> GetCurrentPricesAsync(
        string? sortColumn = "PricePer100g",
        bool ascending = true)
    {
        using var connection = _dbFactory.CreateConnection();
        await connection.OpenAsync();
        // Query with dynamic ORDER BY based on sortColumn
    }

    public async Task<IEnumerable<PriceHistoryPoint>> GetPriceHistoryAsync(int productId)
    {
        // Return time series data for charting
    }

    public async Task<SourceHealthSummary> GetSourceHealthAsync()
    {
        // Aggregate FetchRun data per source
    }
}
```

## Charting

For price history charts, use one of these approaches (in order of preference):

1. **Chart.js via Blazor interop** — lightweight, well-documented. Include Chart.js via CDN, call it through `IJSRuntime`. This is the one exception to the "no JS" rule since it is a CDN include, not a build pipeline.

2. **SVG generation in C#** — render simple line charts as inline SVG in Blazor components. More work but zero JS dependency.

3. **BlazorCharts or Radzen** — NuGet packages that wrap charting. Heavier dependency but fastest to implement.

## Component Patterns

Keep components simple and focused:

```razor
@* PriceTable.razor *@
@code {
    [Parameter] public IEnumerable<ProductPriceRow> Products { get; set; }
    [Parameter] public EventCallback<string> OnSort { get; set; }

    private string _currentSort = "PricePer100g";
    private bool _ascending = true;

    private async Task Sort(string column)
    {
        if (_currentSort == column)
            _ascending = !_ascending;
        else
        {
            _currentSort = column;
            _ascending = true;
        }
        await OnSort.InvokeAsync($"{column}:{(_ascending ? "asc" : "desc")}");
    }
}
```

## Styling Guidelines

- Use a minimal CSS approach. Bulma via CDN is fine if you want structure.
- The dashboard is a data tool, not a marketing site. Prioritize readability and data density.
- Use a monospace or tabular font for price columns to maintain alignment.
- Color-code price changes if displaying deltas: green for decreases, red for increases.
- Keep the layout simple: sidebar nav (or top nav) with the four pages listed above.

## Data Display Formatting

- Prices: `$X.XX` (always two decimal places)
- $/100g: `$X.XX/100g`
- Weight: display in grams with no decimals for whole numbers, one decimal for fractional
- Dates: relative for recent ("2 days ago"), absolute for older ("Mar 15, 2026")
- Null/missing data: display "—" (em dash), never blank cells

## Things to Avoid

- Do NOT add write operations to the dashboard — it is read-only
- Do NOT install npm packages or JavaScript build tooling
- Do NOT use Blazor WebAssembly — this is Blazor Server
- Do NOT over-engineer the styling — simple, readable, data-dense
- Do NOT query the database directly from components — always go through DashboardService
- Do NOT add authentication — this is a personal tool on a local network
