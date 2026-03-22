using CoffeeTracker.Core.Models;

namespace CoffeeTracker.Core.Interfaces;

public interface IPriceSnapshotRepository
{
    Task InsertAsync(PriceSnapshot snapshot);
    Task<PriceSnapshot?> GetLatestAsync(int productId);
    Task<IEnumerable<PriceSnapshot>> GetHistoryAsync(int productId);
}
