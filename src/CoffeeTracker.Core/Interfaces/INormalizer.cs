using CoffeeTracker.Core.Models;

namespace CoffeeTracker.Core.Interfaces;

public interface INormalizer
{
    NormalizedProduct Normalize(RawProduct raw);
}
