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

        public SerialDocument Serial { get; init; } = new();

        public DataManConfiguration ToDomain() =>
            new(
                string.IsNullOrWhiteSpace(ToolModel)
                    ? DataManConfiguration.DefaultToolModel
                    : ToolModel,
                string.IsNullOrWhiteSpace(Serial.PortName)
                    ? DataManConfiguration.DefaultPortName
                    : Serial.PortName.Trim(),
                Serial.BaudRate <= 0
                    ? DataManConfiguration.DefaultBaudRate
                    : Serial.BaudRate,
                Serial.DataBits <= 0
                    ? DataManConfiguration.DefaultDataBits
                    : Serial.DataBits,
                string.IsNullOrWhiteSpace(Serial.Parity)
                    ? DataManConfiguration.DefaultParity
                    : Serial.Parity,
                string.IsNullOrWhiteSpace(Serial.StopBits)
                    ? DataManConfiguration.DefaultStopBits
                    : Serial.StopBits,
                Serial.ReadTimeoutMs <= 0
                    ? DataManConfiguration.DefaultReadTimeoutMs
                    : Serial.ReadTimeoutMs);

        public static Document FromDomain(DataManConfiguration configuration) =>
            new()
            {
                ToolModel = configuration.ToolModel,
                Serial = new SerialDocument
                {
                    PortName = configuration.PortName,
                    BaudRate = configuration.BaudRate,
                    DataBits = configuration.DataBits,
                    Parity = configuration.Parity,
                    StopBits = configuration.StopBits,
                    ReadTimeoutMs = configuration.ReadTimeoutMs
                }
            };
    }

    private sealed class SerialDocument
    {
        public string? PortName { get; init; }

        public int BaudRate { get; init; } = DataManConfiguration.DefaultBaudRate;

        public int DataBits { get; init; } = DataManConfiguration.DefaultDataBits;

        public string? Parity { get; init; }

        public string? StopBits { get; init; }

        public int ReadTimeoutMs { get; init; } = DataManConfiguration.DefaultReadTimeoutMs;
    }
}
