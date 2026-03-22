using CoffeeTracker.Core.Models;

namespace CoffeeTracker.Core.Interfaces;

public interface IProductRepository
{
    Task<int> UpsertAsync(int roasterId, NormalizedProduct product);
    Task<IEnumerable<Product>> GetByRoasterAsync(int roasterId);
    Task MarkUnavailableAsync(int roasterId, IEnumerable<string> activeExternalIds);
}
