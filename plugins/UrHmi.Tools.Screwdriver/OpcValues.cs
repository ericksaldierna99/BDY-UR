using System.Reflection;
using System.Text.Json;
using System.Xml.Linq;
using Opc.Ua;

namespace UrHmi.Tools.Screwdriver;

/// <summary>
/// Unwraps OPC UA DataValue / Variant / ExtensionObject / IStructure so the
/// decoder sees <c>overallResultValues</c> as dictionaries of named fields.
/// ComplexTypeSystem 2.0 stand-ins are <see cref="IStructure"/> (indexer +
/// GetFields) whose nested joining values are <see cref="ArrayOf{T}"/> of
/// <see cref="ExtensionObject"/>, not CLR properties named OverallResultValues.
/// Nested JoiningResult in ResultContent often stays binary or JSON when the
/// parent ResultDataType decoded and IJT types did not.
/// </summary>
internal static class OpcValues
{
#pragma warning disable CS0618
    private static IServiceMessageContext? _messageContext;

    public static void SetMessageContext(IServiceMessageContext? context) => _messageContext = context;

    public static void SetMessageContextFromSession(object? session)
    {
        _messageContext = ReadMessageContext(session);
    }

    public static object? Unwrap(object? value) => Unwrap(value, []);

    internal static string FieldKey(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return string.Empty;
        }

        var text = name.Trim();
        var colon = text.IndexOf(':');
        if (colon > 0)
        {
            var prefix = text[..colon];
            if (prefix.All(char.IsDigit)
                || prefix.Equals("s", StringComparison.OrdinalIgnoreCase)
                || prefix.Equals("i", StringComparison.OrdinalIgnoreCase)
                || prefix.Equals("g", StringComparison.OrdinalIgnoreCase)
                || prefix.Equals("b", StringComparison.OrdinalIgnoreCase))
            {
                text = text[(colon + 1)..];
            }
        }

        if (text.StartsWith("ns=", StringComparison.OrdinalIgnoreCase)
            && !text.StartsWith("nsu=", StringComparison.OrdinalIgnoreCase))
        {
            var semi = text.IndexOf(';');
            if (semi >= 0 && semi + 1 < text.Length)
            {
                text = FieldKey(text[(semi + 1)..]);
            }
        }

        return text;
    }

    private static object? Unwrap(object? value, HashSet<object> visited)
    {
        switch (value)
        {
            case null:
                return null;
            case DataValue data:
                return Unwrap(data.WrappedValue, visited);
            case Variant variant:
                return UnwrapVariant(variant, visited);
            case ExtensionObject extension:
                return UnwrapExtension(extension, visited);
            case ByteString bytes when !bytes.IsNull:
                return bytes.ToArray();
            case IStructure structure:
                return StructureToDictionary(structure, visited);
            case LocalizedText text:
                return text.Text;
            case QualifiedName name:
                return name.Name;
            case XmlElement xml when !xml.IsNull && !string.IsNullOrWhiteSpace(xml.OuterXml):
                return ParseXml(xml.OuterXml) ?? xml.OuterXml;
            case string json when LooksLikeJson(json):
                return ParseJson(json, visited) ?? json;
            case IConvertableToArray convertible:
                return Unwrap(convertible.ToArray(), visited);
            case Array array and not byte[] and not char[]:
                return UnwrapItems(array, visited);
            default:
                return UnwrapNotification(value, visited) ?? value;
        }
    }

    private static object? UnwrapVariant(Variant variant, HashSet<object> visited)
    {
        if (variant.IsNull)
        {
            return null;
        }

        if (variant.TryGetValue(out ExtensionObject extension) && !extension.IsNull)
        {
            return UnwrapExtension(extension, visited);
        }

        if (variant.TryGetValue(out ArrayOf<ExtensionObject> extensions) && !extensions.IsNull)
        {
            return UnwrapItems(extensions, visited);
        }

        if (variant.TryGetValue(out ArrayOf<Variant> variants) && !variants.IsNull)
        {
            return UnwrapItems(variants, visited);
        }

        if (variant.TryGetValue(out ByteString binary) && !binary.IsNull)
        {
            return binary.ToArray();
        }

        if (variant.TryGetValue(out XmlElement xml) && !xml.IsNull && !string.IsNullOrWhiteSpace(xml.OuterXml))
        {
            return ParseXml(xml.OuterXml) ?? xml.OuterXml;
        }

        var boxed = variant.AsBoxedObject(Variant.BoxingBehavior.Legacy)
            ?? variant.AsBoxedObject(Variant.BoxingBehavior.None);
        return Unwrap(boxed, visited);
    }

    private static object? UnwrapExtension(ExtensionObject extension, HashSet<object> visited)
    {
        if (extension.IsNull)
        {
            return null;
        }

        try
        {
            if (extension.TryGetValue(out IEncodeable? encodeable, _messageContext!)
                && encodeable is not null)
            {
                return Unwrap(encodeable, visited);
            }
        }
        catch (Exception)
        {
            // Type dictionary miss: body stays binary / JSON / XML.
        }

        try
        {
            if (extension.TryGetAsJson(out var json, _messageContext!)
                && LooksLikeJson(json))
            {
                return ParseJson(json, visited) ?? json;
            }
        }
        catch (Exception)
        {
        }

        try
        {
            if (extension.TryGetAsXml(out var xml, _messageContext!) && !xml.IsNull)
            {
                return Unwrap(xml, visited);
            }
        }
        catch (Exception)
        {
        }

        try
        {
            if (extension.TryGetAsBinary(out ByteString binary, _messageContext!) && !binary.IsNull)
            {
                return binary.ToArray();
            }
        }
        catch (Exception)
        {
        }

        return Unwrap(extension.Body, visited);
    }

    private static object? UnwrapNotification(object value, HashSet<object> visited)
    {
        if (value is IStructure || !visited.Add(value))
        {
            return null;
        }

        if (value is not IEncodeable && value.GetType().Name.IndexOf("Notification", StringComparison.Ordinal) < 0)
        {
            return null;
        }

        object? inner = null;
        try
        {
            inner = value.GetType().GetProperty("Value", BindingFlags.Instance | BindingFlags.Public)
                ?.GetValue(value);
        }
        catch (Exception)
        {
            return null;
        }

        return inner is DataValue or Variant or ExtensionObject or IStructure
            ? Unwrap(inner, visited)
            : null;
    }

    private static object UnwrapItems<T>(ArrayOf<T> values, HashSet<object> visited)
    {
        var items = new object?[values.Count];
        for (var i = 0; i < values.Count; i++)
        {
            items[i] = Unwrap(values[i], visited);
        }

        return items;
    }

    private static object UnwrapItems(Array array, HashSet<object> visited)
    {
        var items = new object?[array.Length];
        for (var i = 0; i < array.Length; i++)
        {
            items[i] = Unwrap(array.GetValue(i), visited);
        }

        return items;
    }

    private static bool LooksLikeJson(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var start = text.AsSpan().TrimStart();
        return start.Length > 0 && start[0] is '{' or '[';
    }

    private static object? ParseJson(string json, HashSet<object> visited)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return Unwrap(SpinBridgeJson.ToObject(document.RootElement), visited);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static object? ParseXml(string outerXml)
    {
        try
        {
            return XElement.Parse(outerXml);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static object StructureToDictionary(IStructure structure, HashSet<object> visited)
    {
        if (!visited.Add(structure))
        {
            return structure;
        }

        var map = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        var fields = structure.GetFields();
        for (var i = 0; i < fields.Count; i++)
        {
            var fieldName = fields[i].Name ?? string.Empty;
            object? raw;
            try
            {
                raw = string.IsNullOrWhiteSpace(fieldName)
                    ? structure[i]
                    : structure[fieldName];
            }
            catch (Exception)
            {
                try
                {
                    raw = structure[i];
                }
                catch (Exception)
                {
                    continue;
                }
            }

            var unwrapped = Unwrap(raw, visited);
            var name = FieldKey(fieldName);
            if (string.IsNullOrWhiteSpace(name))
            {
                name = $"Field{i}";
            }

            map[name] = unwrapped;
            if (!string.IsNullOrWhiteSpace(fieldName)
                && !string.Equals(fieldName, name, StringComparison.Ordinal))
            {
                map[fieldName] = unwrapped;
            }
        }

        return map;
    }

    private static IServiceMessageContext? ReadMessageContext(object? session)
    {
        var current = session;
        for (var depth = 0; current is not null && depth < 4; depth++)
        {
            var type = current.GetType();
            if (type.GetProperty("MessageContext")?.GetValue(current) is IServiceMessageContext context)
            {
                return context;
            }

            var system = type.GetProperty("SystemContext")?.GetValue(current);
            if (system is null || ReferenceEquals(system, current))
            {
                break;
            }

            current = system;
        }

        return null;
    }
#pragma warning restore CS0618
}
