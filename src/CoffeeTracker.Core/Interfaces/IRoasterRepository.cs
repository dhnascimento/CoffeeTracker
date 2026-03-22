using CoffeeTracker.Core.Models;

namespace CoffeeTracker.Core.Interfaces;

public interface IRoasterRepository
{
    Task<Roaster?> GetBySlugAsync(string slug);
    Task<IEnumerable<Roaster>> GetAllActiveAsync();
    Task<int> UpsertAsync(RoasterConfig config);
}
