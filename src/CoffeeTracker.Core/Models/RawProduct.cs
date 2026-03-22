namespace CoffeeTracker.Core.Models;

public record RawProduct(
    string ExternalId,
    string Name,
    decimal Price,
    decimal Weight,
    string WeightUnit,
    string Currency,
    string? ProductUrl,
    string? VariantJson
);
