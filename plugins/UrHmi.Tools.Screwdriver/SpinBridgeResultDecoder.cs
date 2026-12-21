using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace UrHmi.Tools.Screwdriver;

public readonly record struct SpinBridgeMeasuredPair(double? TorqueNm, double? AngleDeg, double? DepthMm = null);

public static class SpinBridgeResultDecoder
{
    public const string FinalTorqueNm = "Final Torque (Nm)";
    public const string FinalAngleDeg = "Final Angle (°)";
    public const string FinalInsertionDepthMm = "Final Insertion Depth (mm)";

    public static SpinBridgeMeasuredPair Decode(
        IReadOnlyDictionary<string, object?>? fields = null,
        object? overallResultValues = null,
        object? latestResult = null)
    {
        var pair = Extract(OpcValues.Unwrap(overallResultValues));
        pair = Merge(pair, Extract(OpcValues.Unwrap(latestResult)));
        if (fields is not null)
        {
            pair = Merge(pair, ExtractMap(fields));
        }

        return pair;
    }

    internal static string? DescribeFailure(object? latest, SpinBridgeMeasuredPair pair)
    {
        if (pair.TorqueNm is not null || pair.AngleDeg is not null)
        {
            return null;
        }

        var dump = DescribeReceived(latest);
        return latest switch
        {
            byte[] bytes =>
                $"LatestResult is {bytes.Length} undecoded bytes. JoiningResultDataType did not decode. {dump}",
            null => "LatestResult value is empty.",
            _ => "Joining result did not contain overallResultValues Final Torque/Angle. " + dump
        };
    }

    internal static string DescribeReceived(object? value)
    {
        var parts = new List<string>();
        DescribeValue(value, parts, 0);
        return parts.Count == 0 ? "Received empty." : "Received " + string.Join("; ", parts) + ".";
    }

    private static SpinBridgeMeasuredPair Merge(SpinBridgeMeasuredPair left, SpinBridgeMeasuredPair right) =>
        new(
            left.TorqueNm ?? right.TorqueNm,
            left.AngleDeg ?? right.AngleDeg,
            left.DepthMm ?? right.DepthMm);

    private static SpinBridgeMeasuredPair ExtractMap(IReadOnlyDictionary<string, object?> fields)
    {
        var fromContent = ExtractFromResultContent(fields);
        if (fromContent.TorqueNm is not null || fromContent.AngleDeg is not null)
        {
            return fromContent;
        }

        if (TryFindOverall(fields, out var overall, 0))
        {
            var fromOverall = ExtractOverall(overall);
            if (fromOverall.TorqueNm is not null || fromOverall.AngleDeg is not null)
            {
                return fromOverall;
            }
        }

        double? torque = null;
        double? angle = null;
        double? depth = null;
        foreach (var (name, value) in fields)
        {
            Assign(name, value, ref torque, ref angle, ref depth);
        }

        if (torque is null && angle is null)
        {
            return Extract(fields);
        }

        return new SpinBridgeMeasuredPair(torque, angle, depth);
    }

    private static SpinBridgeMeasuredPair Extract(object? value)
    {
        value = OpcValues.Unwrap(value);
        if (value is byte[] binary)
        {
            var fromBinary = ExtractBinary(binary);
            if (fromBinary.TorqueNm is not null || fromBinary.AngleDeg is not null)
            {
                return fromBinary;
            }
        }

        var fromContent = ExtractFromResultContent(value);
        if (fromContent.TorqueNm is not null || fromContent.AngleDeg is not null)
        {
            return fromContent;
        }

        if (TryFindOverall(value, out var overall, 0))
        {
            var fromOverall = ExtractOverall(overall);
            if (fromOverall.TorqueNm is not null || fromOverall.AngleDeg is not null)
            {
                return fromOverall;
            }
        }

        double? torque = null;
        double? angle = null;
        double? depth = null;
        Walk(value, ref torque, ref angle, ref depth, [], 0);
        return new SpinBridgeMeasuredPair(torque, angle, depth);
    }

    /// <summary>
    /// Machinery ResultDataType: LatestResult.ResultContent[0] is JoiningResultDataType
    /// with OverallResultValues. Empty top-level OverallResultValues must not hide this.
    /// </summary>
    private static SpinBridgeMeasuredPair ExtractFromResultContent(object? value)
    {
        if (value is null || !TryGetNamedMember(value, "ResultContent", out var content) || content is null)
        {
            return default;
        }

        var merged = default(SpinBridgeMeasuredPair);
        foreach (var item in Enumerate(content))
        {
            var joining = OpcValues.Unwrap(item) ?? item;
            if (joining is null)
            {
                continue;
            }

            if (joining is byte[] binary)
            {
                merged = Merge(merged, ExtractBinary(binary));
            }
            else if (TryGetNamedMember(joining, "overallResultValues", out var overall) && overall is not null)
            {
                merged = Merge(merged, ExtractOverall(overall));
            }
            else
            {
                merged = Merge(merged, ExtractOverall(joining));
            }

            if (merged.TorqueNm is not null && merged.AngleDeg is not null && merged.DepthMm is not null)
            {
                return merged;
            }
        }

        return merged;
    }

    private static SpinBridgeMeasuredPair ExtractOverall(object? overall)
    {
        double? torque = null;
        double? angle = null;
        double? depth = null;
        foreach (var entry in Enumerate(overall))
        {
            if (!TryResultValue(entry, out var name, out var measured))
            {
                Walk(entry, ref torque, ref angle, ref depth, [], 0);
                continue;
            }

            Assign(name, measured, ref torque, ref angle, ref depth);
        }

        return new SpinBridgeMeasuredPair(torque, angle, depth);
    }

    private static bool TryFindOverall(object? value, out object? overall, int depth)
    {
        overall = null;
        if (value is null || depth > 6)
        {
            return false;
        }

        value = OpcValues.Unwrap(value);
        if (value is null)
        {
            return false;
        }

        if (TryGetNamedMember(value, "overallResultValues", out overall)
            && overall is not null
            && HasItems(overall))
        {
            return true;
        }

        if (TryGetNamedMember(value, "ResultContent", out var content) && content is not null)
        {
            if (TryFindOverall(content, out overall, depth + 1))
            {
                return true;
            }

            foreach (var item in Enumerate(content))
            {
                if (TryFindOverall(item, out overall, depth + 1))
                {
                    return true;
                }
            }
        }

        if (value is IDictionary dictionary)
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                if (TryFindOverall(entry.Value, out overall, depth + 1))
                {
                    return true;
                }
            }

            return false;
        }

        if (value is IEnumerable enumerable
            and not string
            and not byte[]
            and not XNode
            and not XmlNode)
        {
            foreach (var item in enumerable)
            {
                if (TryFindOverall(item, out overall, depth + 1))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool TryGetNamedMember(object value, string name, out object? member)
    {
        member = null;
        if (value is IDictionary dictionary)
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
                if (key is not null && NamesEqual(key, name))
                {
                    member = OpcValues.Unwrap(entry.Value);
                    return member is not null;
                }
            }

            return false;
        }

        foreach (var property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length > 0 || !NamesEqual(property.Name, name))
            {
                continue;
            }

            try
            {
                member = OpcValues.Unwrap(property.GetValue(value));
            }
            catch (Exception)
            {
                return false;
            }

            return member is not null;
        }

        return false;
    }

    private static bool TryResultValue(object? entry, out string? name, out object? measured)
    {
        name = null;
        measured = null;
        if (entry is null)
        {
            return false;
        }

        entry = OpcValues.Unwrap(entry);
        if (entry is null || entry is XNode or XmlNode)
        {
            return false;
        }

        string? foundName = null;
        string? quantityName = null;
        object? foundMeasured = null;
        foreach (var (key, value) in Members(entry))
        {
            if (IsNameProperty(key))
            {
                foundName = ReadName(value);
            }
            else if (IsPhysicalQuantityProperty(key))
            {
                quantityName = NameFromPhysicalQuantity(value);
            }
            else if (IsMeasuredProperty(key))
            {
                foundMeasured = value;
            }
        }

        foundName = string.IsNullOrWhiteSpace(foundName) ? quantityName : foundName;
        if (string.IsNullOrWhiteSpace(foundName))
        {
            return false;
        }

        name = foundName;
        measured = foundMeasured ?? entry;
        return true;
    }

    private static IEnumerable<(string Name, object? Value)> Members(object value)
    {
        if (value is IDictionary dictionary)
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
                if (key is not null)
                {
                    yield return (key, OpcValues.Unwrap(entry.Value));
                }
            }

            yield break;
        }

        foreach (var property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length > 0)
            {
                continue;
            }

            object? propertyValue;
            try
            {
                propertyValue = property.GetValue(value);
            }
            catch (Exception)
            {
                continue;
            }

            yield return (property.Name, OpcValues.Unwrap(propertyValue));
        }
    }

    private static IEnumerable<object?> Enumerate(object? value)
    {
        value = OpcValues.Unwrap(value);
        switch (value)
        {
            case null:
                yield break;
            case string or byte[] or XNode or XmlNode:
                yield return value;
                yield break;
            case IEnumerable enumerable and not IDictionary:
                foreach (var item in enumerable)
                {
                    yield return item;
                }

                yield break;
            default:
                yield return value;
                yield break;
        }
    }

    private static void Walk(
        object? value,
        ref double? torque,
        ref double? angle,
        ref double? depth,
        HashSet<object> visited,
        int depthLevel)
    {
        if (value is null || depthLevel > 8 || torque is not null && angle is not null && depth is not null)
        {
            return;
        }

        value = OpcValues.Unwrap(value);
        if (value is null)
        {
            return;
        }

        switch (value)
        {
            case byte[] binary:
                var fromBinary = ExtractBinary(binary);
                torque ??= fromBinary.TorqueNm;
                angle ??= fromBinary.AngleDeg;
                depth ??= fromBinary.DepthMm;
                return;
            case string text:
                Assign(text, null, ref torque, ref angle, ref depth);
                return;
            case XmlNode node:
                WalkXmlElement(XElement.Load(node.CreateNavigator()!.ReadSubtree()), ref torque, ref angle, ref depth);
                return;
            case XElement element:
                WalkXmlElement(element, ref torque, ref angle, ref depth);
                return;
            case XDocument document when document.Root is { } root:
                WalkXmlElement(root, ref torque, ref angle, ref depth);
                return;
        }

        if (!IsScalar(value) && !visited.Add(value))
        {
            return;
        }

        if (TryResultValue(value, out var resultName, out var measured))
        {
            Assign(resultName, measured, ref torque, ref angle, ref depth);
            Walk(measured, ref torque, ref angle, ref depth, visited, depthLevel + 1);
            // Do not return: ResultDataType may have Name plus ResultContent[0].
        }

        if (TryGetNamedMember(value, "ResultContent", out var body) && body is not null)
        {
            Walk(body, ref torque, ref angle, ref depth, visited, depthLevel + 1);
        }

        if (value is IDictionary dictionary)
        {
            foreach (DictionaryEntry entry in dictionary)
            {
                var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
                Assign(key, entry.Value, ref torque, ref angle, ref depth);
                Walk(entry.Value, ref torque, ref angle, ref depth, visited, depthLevel + 1);
            }

            return;
        }

        if (value is IEnumerable enumerable and not string and not byte[])
        {
            foreach (var item in enumerable)
            {
                Walk(item, ref torque, ref angle, ref depth, visited, depthLevel + 1);
                if (torque is not null && angle is not null && depth is not null)
                {
                    return;
                }
            }

            return;
        }

        if (IsScalar(value))
        {
            return;
        }

        foreach (var (propertyName, propertyValue) in Members(value))
        {
            Assign(propertyName, propertyValue, ref torque, ref angle, ref depth);
            Walk(propertyValue, ref torque, ref angle, ref depth, visited, depthLevel + 1);
        }
    }

    private static void WalkXmlElement(XElement root, ref double? torque, ref double? angle, ref double? depth)
    {
        foreach (var element in root.DescendantsAndSelf())
        {
            var local = element.Name.LocalName;
            Assign(local, element.Value, ref torque, ref angle, ref depth);
            var name = element.Attribute("Name")?.Value
                ?? element.Attribute("name")?.Value
                ?? element.Element(element.Name.Namespace + "Name")?.Value
                ?? element.Element(element.Name.Namespace + "name")?.Value
                ?? FindChild(element, "Name", "BrowseName", "DisplayName");
            var measured = FindChild(
                element,
                "MeasuredValue",
                "measuredValue",
                "Value",
                "value",
                "ResultValue");
            if (!string.IsNullOrWhiteSpace(name))
            {
                Assign(name, measured ?? element.Value, ref torque, ref angle, ref depth);
            }
        }
    }

    private static string? FindChild(XElement element, params string[] names)
    {
        foreach (var child in element.Elements())
        {
            if (names.Any(name => string.Equals(child.Name.LocalName, name, StringComparison.OrdinalIgnoreCase)))
            {
                return child.Value;
            }
        }

        return null;
    }

    private static void Assign(
        string? name,
        object? value,
        ref double? torque,
        ref double? angle,
        ref double? depth)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        if (!TryToDouble(value, out var number) && !TryExtractMeasured(value, out number))
        {
            return;
        }

        if (torque is null && IsTorqueName(name))
        {
            torque = number;
        }
        else if (angle is null && IsAngleName(name))
        {
            angle = number;
        }
        else if (depth is null && IsDepthName(name))
        {
            depth = number;
        }
    }

    internal static bool IsTorqueName(string name)
    {
        var normalized = Normalize(name);
        return normalized is "final torque" or "final torque (nm)" or "final torque nm"
            or "finaltorque" or "finaltorquenm" or "torque" or "torquenm"
            || ContainsIgnoreCase(normalized, "final torque")
            || (ContainsIgnoreCase(normalized, "torque")
                && ContainsIgnoreCase(normalized, "nm")
                && (ContainsIgnoreCase(normalized, "final") || normalized is "torque nm"));
    }

    internal static bool IsAngleName(string name)
    {
        var normalized = Normalize(name);
        return normalized is "final angle" or "final angle (°)" or "final angle (deg)"
            or "final angle deg" or "finalangle" or "finalangledeg"
            or "angle" or "angledeg" or "angle deg"
            || ContainsIgnoreCase(normalized, "final angle")
            || (ContainsIgnoreCase(normalized, "angle")
                && ContainsIgnoreCase(normalized, "final")
                && (ContainsIgnoreCase(normalized, "deg") || normalized.Contains('°')));
    }

    internal static bool IsDepthName(string name)
    {
        var normalized = Normalize(name);
        return ContainsIgnoreCase(normalized, "insertion depth")
            || normalized is "final insertion depth" or "final insertion depth (mm)"
            or "finalinsertiondepth";
    }

    internal static bool IsOverallName(string name) =>
        Normalize(name).Replace(" ", "", StringComparison.Ordinal)
            .Contains("overallresultvalues", StringComparison.Ordinal);

    private static bool HasItems(object? value)
    {
        value = OpcValues.Unwrap(value);
        switch (value)
        {
            case null:
                return false;
            case string or byte[] or XNode or XmlNode or IDictionary:
                return true;
            case IEnumerable enumerable:
                foreach (var _ in enumerable)
                {
                    return true;
                }

                return false;
            default:
                return true;
        }
    }

    private static bool NamesEqual(string actual, string expected) =>
        string.Equals(
            Normalize(OpcValues.FieldKey(actual)).Replace(" ", "", StringComparison.Ordinal),
            Normalize(OpcValues.FieldKey(expected)).Replace(" ", "", StringComparison.Ordinal),
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// IJT JoiningResultDataType / ResultValueDataType binary: EncodingMask,
    /// then MeasuredValue as a raw Double (no Variant tag) immediately before
    /// the UA String Name. ComplexTypeSystem often leaves this as ByteString
    /// (~7 KB with traces). Legacy leftover bytes used Variant Double 0x0B
    /// after the UTF-8 name.
    /// </summary>
    private static SpinBridgeMeasuredPair ExtractBinary(byte[] data)
    {
        double? torque = null;
        double? angle = null;
        double? depth = null;
        foreach (var (name, index, byteCount) in FindBinaryNames(data))
        {
            if (!TryReadMeasuredAroundName(data, index, byteCount, out var number))
            {
                continue;
            }

            Assign(name, number, ref torque, ref angle, ref depth);
            if (torque is not null && angle is not null && depth is not null)
            {
                break;
            }
        }

        return new SpinBridgeMeasuredPair(torque, angle, depth);
    }

    private static IEnumerable<(string Name, int Index, int ByteCount)> FindBinaryNames(byte[] data)
    {
        var seen = new HashSet<int>();
        string[] names =
        [
            "final insertion depth",
            "Final Insertion Depth (mm)",
            "FinalInsertionDepth",
            "final torque",
            "Final Torque (Nm)",
            "FinalTorque",
            "final angle",
            "Final Angle (°)",
            "Final Angle (deg)",
            "FinalAngle"
        ];

        foreach (var name in names)
        {
            var needle = Encoding.UTF8.GetBytes(name);
            var index = IndexOfIgnoreCase(data, needle);
            if (index >= 0 && seen.Add(index))
            {
                yield return (name, index, needle.Length);
            }
        }

        foreach (var hit in FindLengthPrefixedNames(data))
        {
            if (seen.Add(hit.Index))
            {
                yield return hit;
            }
        }
    }

    private static IEnumerable<(string Name, int Index, int ByteCount)> FindLengthPrefixedNames(byte[] data)
    {
        var end = data.Length - 8;
        for (var i = 0; i <= end; i++)
        {
            var length = BitConverter.ToInt32(data, i);
            if (length < 4 || length > 80 || i + 4 + length > data.Length)
            {
                continue;
            }

            if (!IsUtf8Name(data, i + 4, length))
            {
                continue;
            }

            var name = Encoding.UTF8.GetString(data, i + 4, length);
            if (IsTorqueName(name) || IsAngleName(name) || IsDepthName(name))
            {
                yield return (name, i + 4, length);
            }
        }
    }

    private static bool TryReadMeasuredAroundName(byte[] data, int nameIndex, int nameBytes, out double number)
    {
        var after = nameIndex + nameBytes;
        if (after < data.Length
            && data[after] == 11
            && TryDoubleAt(data, after + 1, out number))
        {
            return true;
        }

        if (nameIndex >= 4 && BitConverter.ToInt32(data, nameIndex - 4) == nameBytes)
        {
            if (TryDoubleAt(data, nameIndex - 12, out number))
            {
                return true;
            }

            if (nameIndex >= 13
                && data[nameIndex - 5] is 1 or 2 or 3
                && TryDoubleAt(data, nameIndex - 13, out number))
            {
                return true;
            }
        }

        return TryReadDoubleAfter(data, after, out number);
    }

    private static int IndexOfIgnoreCase(byte[] haystack, byte[] needle)
    {
        if (needle.Length == 0 || haystack.Length < needle.Length)
        {
            return -1;
        }

        var end = haystack.Length - needle.Length;
        for (var i = 0; i <= end; i++)
        {
            var matched = true;
            for (var j = 0; j < needle.Length; j++)
            {
                if (AsciiFold(haystack[i + j]) != AsciiFold(needle[j]))
                {
                    matched = false;
                    break;
                }
            }

            if (matched)
            {
                return i;
            }
        }

        return -1;
    }

    private static byte AsciiFold(byte value) =>
        value is >= (byte)'A' and <= (byte)'Z' ? (byte)(value + 32) : value;

    private static bool IsUtf8Name(byte[] data, int start, int length)
    {
        for (var i = 0; i < length; i++)
        {
            var b = data[start + i];
            if (b < 0x20 && b is not (byte)'\t')
            {
                return false;
            }
        }

        try
        {
            Encoding.UTF8.GetString(data, start, length);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static bool TryReadDoubleAfter(byte[] data, int start, out double number)
    {
        var limit = Math.Min(data.Length - 9, start + 96);
        for (var i = Math.Max(0, start); i <= limit; i++)
        {
            if (data[i] != 11)
            {
                continue;
            }

            if (TryDoubleAt(data, i + 1, out number))
            {
                return true;
            }
        }

        number = 0;
        return false;
    }

    private static bool TryDoubleAt(byte[] data, int index, out double number)
    {
        number = 0;
        if (index < 0 || index > data.Length - 8)
        {
            return false;
        }

        number = BitConverter.ToDouble(data, index);
        return !double.IsNaN(number) && !double.IsInfinity(number) && Math.Abs(number) < 1_000_000;
    }

    private static void DescribeValue(object? value, List<string> parts, int depth)
    {
        if (parts.Count >= 10 || depth > 5)
        {
            return;
        }

        switch (value)
        {
            case null:
                parts.Add("null");
                return;
            case byte[] bytes:
                parts.Add($"{bytes.Length} undecoded bytes");
                return;
            case string text:
                parts.Add(LooksLikeJson(text) ? "JSON string" : $"string '{TrimDump(text, 40)}'");
                return;
            case IDictionary dictionary:
                var keys = new List<string>();
                object? content = null;
                foreach (DictionaryEntry entry in dictionary)
                {
                    var key = Convert.ToString(entry.Key, CultureInfo.InvariantCulture);
                    if (key is not null)
                    {
                        keys.Add(OpcValues.FieldKey(key));
                    }

                    if (key is not null && NamesEqual(key, "ResultContent"))
                    {
                        content = entry.Value;
                    }
                }

                parts.Add("Dictionary keys=" + string.Join(",", keys.Take(8)));
                if (content is not null)
                {
                    DescribeResultContent(content, parts, depth + 1);
                }

                return;
            case IEnumerable enumerable and not string:
                DescribeResultContent(enumerable, parts, depth);
                return;
            default:
                parts.Add(value.GetType().Name);
                foreach (var (name, member) in Members(value))
                {
                    if (NamesEqual(name, "ResultContent"))
                    {
                        DescribeResultContent(member, parts, depth + 1);
                    }
                }

                return;
        }
    }

    private static void DescribeResultContent(object? content, List<string> parts, int depth)
    {
        var items = Enumerate(content).ToArray();
        parts.Add($"ResultContent[{items.Length}]");
        if (items.Length == 0)
        {
            return;
        }

        DescribeValue(OpcValues.Unwrap(items[0]) ?? items[0], parts, depth + 1);
    }

    private static bool LooksLikeJson(string text)
    {
        var start = text.AsSpan().TrimStart();
        return start.Length > 0 && start[0] is '{' or '[';
    }

    private static string TrimDump(string text, int max)
    {
        var trimmed = text.Trim();
        return trimmed.Length <= max ? trimmed : trimmed[..max] + "…";
    }

    private static string Normalize(string name)
    {
        var text = ReadName(name) ?? name;
        return string.Join(
            " ",
            text.Replace('_', ' ').Replace('-', ' ').Trim().ToLowerInvariant()
                .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static string? ReadName(object? value) => value switch
    {
        null => null,
        string text => text.Trim(),
        _ => Convert.ToString(
                value.GetType().GetProperty("Text")?.GetValue(value) ?? value,
                CultureInfo.InvariantCulture)
            ?.Trim()
    };

    private static bool ContainsIgnoreCase(string text, string value) =>
        text.Contains(value, StringComparison.OrdinalIgnoreCase);

    private static bool EqualsAnyIgnoreCase(string actual, params string[] names) =>
        names.Any(name => string.Equals(actual, name, StringComparison.OrdinalIgnoreCase));

    private static bool IsNameProperty(string name) =>
        EqualsAnyIgnoreCase(name, "Name", "BrowseName", "DisplayName", "Text");

    private static bool IsPhysicalQuantityProperty(string name) =>
        EqualsAnyIgnoreCase(name, "PhysicalQuantity");

    private static string? NameFromPhysicalQuantity(object? value)
    {
        if (TryToDouble(value, out var number))
        {
            return (int)number switch
            {
                2 => FinalTorqueNm,
                3 => FinalAngleDeg,
                6 => FinalInsertionDepthMm,
                _ => null
            };
        }

        var text = ReadName(value);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (IsTorqueName(text))
        {
            return FinalTorqueNm;
        }

        if (IsAngleName(text))
        {
            return FinalAngleDeg;
        }

        return IsDepthName(text) || Normalize(text) is "distance" or "length" or "depth"
            ? FinalInsertionDepthMm
            : null;
    }

    private static bool IsMeasuredProperty(string name) =>
        EqualsAnyIgnoreCase(name, "MeasuredValue", "Measured");

    private static bool IsValueProperty(string name) =>
        IsMeasuredProperty(name)
        || EqualsAnyIgnoreCase(name, "Value", "ResultValue", "Body");

    private static bool TryExtractMeasured(object? value, out double number)
    {
        number = 0;
        if (value is null || IsScalar(value) || value is byte[])
        {
            return false;
        }

        foreach (var (key, inner) in Members(value))
        {
            if (IsValueProperty(key) && TryToDouble(inner, out number))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsScalar(object value)
    {
        if (value is string or byte[] or char[])
        {
            return true;
        }

        var type = value.GetType();
        return type.IsPrimitive || type.IsEnum
            || value is decimal or DateTime or DateTimeOffset or Guid or TimeSpan;
    }

    internal static bool TryToDouble(object? value, out double number)
    {
        value = OpcValues.Unwrap(value);
        switch (value)
        {
            case null:
                number = 0;
                return false;
            case double d:
                number = d;
                return !double.IsNaN(d);
            case float f:
                number = f;
                return true;
            case decimal m:
                number = (double)m;
                return true;
            case int i:
                number = i;
                return true;
            case long l:
                number = l;
                return true;
            case uint u:
                number = u;
                return true;
            case short s:
                number = s;
                return true;
            case byte b:
                number = b;
                return true;
            case string text:
                return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
            default:
                var inner = value.GetType().GetProperty("Value")?.GetValue(value)
                    ?? value.GetType().GetProperty("WrappedValue")?.GetValue(value);
                if (inner is not null && !ReferenceEquals(inner, value))
                {
                    return TryToDouble(inner, out number);
                }

                number = 0;
                return false;
        }
    }
}
