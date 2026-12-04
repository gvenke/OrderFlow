using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;

namespace OrderFlow.SharedInfrastructure.Configuration;

public static class SharedUserSecrets
{
    public const string StoreId = "OrderFlow.Shared.Development";

    public static IConfigurationBuilder AddSharedUserSecrets(this IConfigurationBuilder configuration)
    {
        return configuration.AddUserSecrets(StoreId);
    }

    public static void InsertSharedUserSecrets(this ConfigurationManager configuration)
    {
        var shared = new ConfigurationBuilder().AddSharedUserSecrets();
        // Shared secrets override appsettings. Project secrets, environment variables and arguments still take priority.
        var index = configuration.Sources.ToList().FindLastIndex(source =>
            source is JsonConfigurationSource json
            && (json.Path == "appsettings.json" || json.Path == "appsettings.Development.json")) + 1;
        foreach (var source in shared.Sources)
            configuration.Sources.Insert(index++, source);
    }
}