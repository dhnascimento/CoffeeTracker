using CoffeeTracker.Core.Models;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace CoffeeTracker.Pipeline.Configuration;

public class ConfigLoader
{
    private readonly string _configDirectory;
    private readonly IDeserializer _deserializer;

    public ConfigLoader(string configDirectory)
    {
        _configDirectory = configDirectory;
        _deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();
    }

    public IEnumerable<RoasterConfig> LoadAll()
    {
        var configPath = Path.Combine(_configDirectory, "roasters");
        if (!Directory.Exists(configPath))
            return Enumerable.Empty<RoasterConfig>();

        return Directory.GetFiles(configPath, "*.yaml")
            .Select(Load)
            .ToList();
    }

    public RoasterConfig Load(string filePath)
    {
        var yaml = File.ReadAllText(filePath);
        return _deserializer.Deserialize<RoasterConfig>(yaml);
    }
}
