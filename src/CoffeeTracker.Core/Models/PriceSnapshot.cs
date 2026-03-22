namespace CoffeeTracker.Core.Models;

public class PriceSnapshot
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public decimal PriceCAD { get; set; }
    public decimal WeightGrams { get; set; }
    public decimal PricePer100g { get; set; }
    public string? VariantInfo { get; set; }
    public DateTime FetchedAt { get; set; }
}
