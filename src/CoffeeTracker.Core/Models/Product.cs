namespace CoffeeTracker.Core.Models;

public class Product
{
    public int Id { get; set; }
    public int RoasterId { get; set; }
    public string ExternalId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? ProductUrl { get; set; }
    public bool IsAvailable { get; set; } = true;
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
}
