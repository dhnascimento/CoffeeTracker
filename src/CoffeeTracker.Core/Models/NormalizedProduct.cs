namespace CoffeeTracker.Core.Models;

public record NormalizedProduct(
    string ExternalId,
    string Name,
    decimal PriceCAD,
    decimal WeightGrams,
    decimal PricePer100g,
    string? ProductUrl,
    string? VariantJson
);
