using System.Text.Json;
using UrHmi.Domain.Configuration;

namespace UrHmi.Tools.Jems;

public sealed class JemsConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public static string ResolvePath(string? directory = null)
    {
        var dir = directory
            ?? Path.GetDirectoryName(typeof(JemsConfigStore).Assembly.Location)
            ?? AppContext.BaseDirectory;
        return Path.Combine(dir, JemsConfiguration.FileName);
    }

    public static JemsConfiguration LoadOrCreate(string? directory = null)
    {
        var path = ResolvePath(directory);
        if (!File.Exists(path))
        {
            var created = JemsConfiguration.CreateDefault();
            Save(created, path);
            return created;
        }

        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            if (ContainsRejectedSensitiveProperty(document.RootElement, out _))
            {
                return JemsConfiguration.CreateDefault();
            }

            var loaded = document.RootElement.Deserialize<Document>(JsonOptions);
            var configuration = loaded?.ToDomain() ?? JemsConfiguration.CreateDefault();
            if (!JemsConfiguration.IsValidSignInUrl(configuration.SignInUrl))
            {
                configuration = configuration with { SignInUrl = JemsConfiguration.DefaultSignInUrl };
            }

            if (!JemsConfiguration.IsValidGetWipUrl(configuration.GetWipUrl))
            {
                configuration = configuration with { GetWipUrl = JemsConfiguration.DefaultGetWipUrl };
            }

            if (!JemsConfiguration.IsValidStartWipUrl(configuration.StartWipUrl))
            {
                configuration = configuration with { StartWipUrl = JemsConfiguration.DefaultStartWipUrl };
            }

            if (!JemsConfiguration.IsValidAutoAssembleWipUrl(configuration.AutoAssembleWipUrl))
            {
                configuration = configuration with { AutoAssembleWipUrl = JemsConfiguration.DefaultAutoAssembleWipUrl };
            }

            if (!JemsConfiguration.IsValidCompleteWipUrl(configuration.CompleteWipUrl))
            {
                configuration = configuration with { CompleteWipUrl = JemsConfiguration.DefaultCompleteWipUrl };
            }

            return configuration;
        }
        catch (JsonException)
        {
            return JemsConfiguration.CreateDefault();
        }
    }

    public static void Save(JemsConfiguration configuration, string path)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (configuration.Validate().Count > 0)
        {
            throw new InvalidOperationException("JEMS configuration is invalid.");
        }

        var json = JsonSerializer.Serialize(Document.FromDomain(configuration), JsonOptions);
        using (var probe = JsonDocument.Parse(json))
        {
            if (ContainsRejectedSensitiveProperty(probe.RootElement, out var sensitiveName))
            {
                throw new InvalidOperationException(
                    $"Refusing to persist JEMS configuration because it contains sensitive key '{sensitiveName}'.");
            }
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temp = path + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// <c>password</c> is the login placeholder for this plugin (empty in the committed file).
    /// Other secret names such as token, apikey, and secret still reject the file.
    /// </summary>
    internal static bool ContainsRejectedSensitiveProperty(JsonElement element, out string? name)
    {
        name = null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (IsRejectedSensitive(property.Name))
                    {
                        name = property.Name;
                        return true;
                    }

                    if (ContainsRejectedSensitiveProperty(property.Value, out name))
                    {
                        return true;
                    }
                }

                return false;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (ContainsRejectedSensitiveProperty(item, out name))
                    {
                        return true;
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private static bool IsRejectedSensitive(string propertyName)
    {
        if (string.Equals(propertyName, "password", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (string.Equals(propertyName, "userToken", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(propertyName, "UserToken", StringComparison.Ordinal))
        {
            return true;
        }

        return SensitiveConfigurationKeys.IsSensitive(propertyName);
    }

    private sealed class Document
    {
        public string? User { get; init; }

        public string? Password { get; init; }

        public string? SignInUrl { get; init; }

        public string? GetWipUrl { get; init; }

        public string? StartWipUrl { get; init; }

        public string? AutoAssembleWipUrl { get; init; }

        public string? CompleteWipUrl { get; init; }

        [System.Text.Json.Serialization.JsonPropertyName("RouteStep")]
        public string? RouteStep { get; init; }

        public JemsConfiguration ToDomain() =>
            new(
                User ?? string.Empty,
                Password ?? string.Empty,
                string.IsNullOrWhiteSpace(SignInUrl)
                    ? JemsConfiguration.DefaultSignInUrl
                    : SignInUrl.Trim(),
                string.IsNullOrWhiteSpace(GetWipUrl)
                    ? JemsConfiguration.DefaultGetWipUrl
                    : GetWipUrl.Trim(),
                string.IsNullOrWhiteSpace(RouteStep)
                    ? JemsConfiguration.DefaultRouteStep
                    : RouteStep.Trim(),
                string.IsNullOrWhiteSpace(StartWipUrl)
                    ? JemsConfiguration.DefaultStartWipUrl
                    : StartWipUrl.Trim(),
                string.IsNullOrWhiteSpace(AutoAssembleWipUrl)
                    ? JemsConfiguration.DefaultAutoAssembleWipUrl
                    : AutoAssembleWipUrl.Trim(),
                string.IsNullOrWhiteSpace(CompleteWipUrl)
                    ? JemsConfiguration.DefaultCompleteWipUrl
                    : CompleteWipUrl.Trim());

        public static Document FromDomain(JemsConfiguration configuration) =>
            new()
            {
                User = configuration.User ?? string.Empty,
                Password = configuration.Password ?? string.Empty,
                SignInUrl = configuration.SignInUrl ?? JemsConfiguration.DefaultSignInUrl,
                GetWipUrl = configuration.GetWipUrl ?? JemsConfiguration.DefaultGetWipUrl,
                StartWipUrl = configuration.StartWipUrl ?? JemsConfiguration.DefaultStartWipUrl,
                AutoAssembleWipUrl = configuration.AutoAssembleWipUrl ?? JemsConfiguration.DefaultAutoAssembleWipUrl,
                CompleteWipUrl = configuration.CompleteWipUrl ?? JemsConfiguration.DefaultCompleteWipUrl,
                RouteStep = string.IsNullOrWhiteSpace(configuration.RouteStep)
                    ? JemsConfiguration.DefaultRouteStep
                    : configuration.RouteStep
            };
    }
}
