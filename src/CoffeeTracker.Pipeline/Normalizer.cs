using CoffeeTracker.Core.Interfaces;
using CoffeeTracker.Core.Models;
using Microsoft.Extensions.Logging;

namespace CoffeeTracker.Pipeline;

public class Normalizer : INormalizer
{
    private readonly ILogger<Normalizer> _logger;

    public Normalizer(ILogger<Normalizer> logger)
    {
        _logger = logger;
    }

    public NormalizedProduct Normalize(RawProduct raw)
    {
        var weightGrams = ConvertToGrams(raw.Weight, raw.WeightUnit);
        var priceCAD = raw.Price; // All Toronto roasters use CAD

        if (weightGrams <= 0)
        {
            _logger.LogWarning("Skipping product '{Name}': invalid weight {Weight}{Unit}",
                raw.Name, raw.Weight, raw.WeightUnit);
            return null!;
        }

        if (priceCAD <= 0)
        {
            _logger.LogWarning("Skipping product '{Name}': invalid price {Price}",
                raw.Name, raw.Price);
            return null!;
        }

        var pricePer100g = (priceCAD / weightGrams) * 100m;

        return new NormalizedProduct(
            ExternalId: raw.ExternalId,
            Name: raw.Name,
            PriceCAD: priceCAD,
            WeightGrams: weightGrams,
            PricePer100g: Math.Round(pricePer100g, 2),
            ProductUrl: raw.ProductUrl,
            VariantJson: raw.VariantJson
        );
    }

    private static decimal ConvertToGrams(decimal weight, string unit)
    {
        return unit.ToLowerInvariant() switch
        {
            "g" => weight,
            "oz" => weight * 28.3495m,
            "lb" => weight * 453.592m,
            "kg" => weight * 1000m,
            _ => 0m
        };
    }
}
