using System.Text.Json;
using UrHmi.Domain.Configuration;

namespace UrHmi.Tools.DataMan;

public sealed class DataManConfigStore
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
            ?? Path.GetDirectoryName(typeof(DataManConfigStore).Assembly.Location)
            ?? AppContext.BaseDirectory;
        return Path.Combine(dir, DataManConfiguration.FileName);
    }

    public static DataManConfiguration LoadOrCreate(string? directory = null)
    {
        var path = ResolvePath(directory);
        if (!File.Exists(path))
        {
            var created = DataManConfiguration.CreateDefault();
            Save(created, path);
            return created;
        }

        try
        {
            using var stream = File.OpenRead(path);
            using var document = JsonDocument.Parse(stream);
            if (ContainsSensitiveProperty(document.RootElement, out _))
            {
                return DataManConfiguration.CreateDefault();
            }

            var loaded = document.RootElement.Deserialize<Document>(JsonOptions);
            var configuration = loaded?.ToDomain() ?? DataManConfiguration.CreateDefault();
            return configuration.Validate().Count == 0
                ? configuration
                : DataManConfiguration.CreateDefault();
        }
        catch (JsonException)
        {
            return DataManConfiguration.CreateDefault();
        }
    }

    public static void Save(DataManConfiguration configuration, string path)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (configuration.Validate().Count > 0)
        {
            throw new InvalidOperationException("DataMan configuration is invalid.");
        }

        var json = JsonSerializer.Serialize(Document.FromDomain(configuration), JsonOptions);
        using (var probe = JsonDocument.Parse(json))
        {
            if (ContainsSensitiveProperty(probe.RootElement, out var sensitiveName))
            {
                throw new InvalidOperationException(
                    $"Refusing to persist DataMan configuration because it contains sensitive key '{sensitiveName}'.");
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

    internal static bool ContainsSensitiveProperty(JsonElement element, out string? name)
    {
        name = null;
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    if (SensitiveConfigurationKeys.IsSensitive(property.Name))
                    {
                        name = property.Name;
                        return true;
                    }

                    if (ContainsSensitiveProperty(property.Value, out name))
                    {
                        return true;
                    }
                }

                return false;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    if (ContainsSensitiveProperty(item, out name))
                    {
                        return true;
                    }
                }

                return false;
            default:
                return false;
        }
    }

    private sealed class Document
    {
        public string? ToolModel { get; init; }

        public TcpDocument Tcp { get; init; } = new();

        public DataManConfiguration ToDomain() =>
            new(
                string.IsNullOrWhiteSpace(ToolModel)
                    ? DataManConfiguration.DefaultToolModel
                    : ToolModel,
                Tcp.Host?.Trim() ?? DataManConfiguration.DefaultHost,
                Tcp.Port <= 0
                    ? DataManConfiguration.DefaultPort
                    : Tcp.Port,
                Tcp.ReadTimeoutMs <= 0
                    ? DataManConfiguration.DefaultReadTimeoutMs
                    : Tcp.ReadTimeoutMs,
                Tcp.ConnectTimeoutMs <= 0
                    ? DataManConfiguration.DefaultConnectTimeoutMs
                    : Tcp.ConnectTimeoutMs);

        public static Document FromDomain(DataManConfiguration configuration) =>
            new()
            {
                ToolModel = configuration.ToolModel,
                Tcp = new TcpDocument
                {
                    Host = configuration.Host,
                    Port = configuration.Port,
                    ReadTimeoutMs = configuration.ReadTimeoutMs,
                    ConnectTimeoutMs = configuration.ConnectTimeoutMs
                }
            };
    }

    private sealed class TcpDocument
    {
        public string? Host { get; init; }

        public int Port { get; init; } = DataManConfiguration.DefaultPort;

        public int ReadTimeoutMs { get; init; } = DataManConfiguration.DefaultReadTimeoutMs;

        public int ConnectTimeoutMs { get; init; } = DataManConfiguration.DefaultConnectTimeoutMs;
    }
}
