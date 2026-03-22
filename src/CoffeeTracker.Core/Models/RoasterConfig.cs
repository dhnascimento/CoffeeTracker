namespace CoffeeTracker.Core.Models;

public class RoasterConfig
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public string AdapterType { get; set; } = string.Empty;
    public string? CollectionUrl { get; set; }
    public string? ProductSelector { get; set; }
    public string? NameSelector { get; set; }
    public string? PriceSelector { get; set; }
    public string? WeightSelector { get; set; }
}
