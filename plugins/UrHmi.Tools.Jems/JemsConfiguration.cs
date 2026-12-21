using System.Globalization;
using System.Text;
using System.Text.Json;
using UrHmi.Domain.Process;

namespace UrHmi.Tools.Jems;

public sealed record JemsConfiguration(
    string User,
    string Password,
    string SignInUrl,
    string GetWipUrl,
    string RouteStep,
    string StartWipUrl,
    string AutoAssembleWipUrl,
    string CompleteWipUrl)
{
    public const string FileName = "jems.json";

    public const string DefaultSignInUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/user/signin";

    public const string DefaultGetWipUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=";

    public const string DefaultRouteStep = "SCREW ASSY 10";

    public const string DefaultStartWipUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/{WipId}/start";

    public const string DefaultAutoAssembleWipUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/{WipId}/autoAssemble";

    public const string DefaultCompleteWipUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/{WipId}/complete";

    public const string WipIdPlaceholder = "{WipId}";

    public const string StartWipResourceName = "screw";

    public JemsConfiguration(string user, string password, string signInUrl)
        : this(
            user,
            password,
            signInUrl,
            DefaultGetWipUrl,
            DefaultRouteStep,
            DefaultStartWipUrl,
            DefaultAutoAssembleWipUrl,
            DefaultCompleteWipUrl)
    {
    }

    public JemsConfiguration(string user, string password, string signInUrl, string getWipUrl)
        : this(
            user,
            password,
            signInUrl,
            getWipUrl,
            DefaultRouteStep,
            DefaultStartWipUrl,
            DefaultAutoAssembleWipUrl,
            DefaultCompleteWipUrl)
    {
    }

    public JemsConfiguration(string user, string password, string signInUrl, string getWipUrl, string routeStep)
        : this(
            user,
            password,
            signInUrl,
            getWipUrl,
            routeStep,
            DefaultStartWipUrl,
            DefaultAutoAssembleWipUrl,
            DefaultCompleteWipUrl)
    {
    }

    public JemsConfiguration(
        string user,
        string password,
        string signInUrl,
        string getWipUrl,
        string routeStep,
        string startWipUrl)
        : this(
            user,
            password,
            signInUrl,
            getWipUrl,
            routeStep,
            startWipUrl,
            DefaultAutoAssembleWipUrl,
            DefaultCompleteWipUrl)
    {
    }

    public JemsConfiguration(
        string user,
        string password,
        string signInUrl,
        string getWipUrl,
        string routeStep,
        string startWipUrl,
        string autoAssembleWipUrl)
        : this(user, password, signInUrl, getWipUrl, routeStep, startWipUrl, autoAssembleWipUrl, DefaultCompleteWipUrl)
    {
    }

    public static JemsConfiguration CreateDefault() =>
        new(
            string.Empty,
            string.Empty,
            DefaultSignInUrl,
            DefaultGetWipUrl,
            DefaultRouteStep,
            DefaultStartWipUrl,
            DefaultAutoAssembleWipUrl,
            DefaultCompleteWipUrl);

    public static bool IsValidSignInUrl(string? url) => IsValidHttpUrl(url);

    public static bool IsValidGetWipUrl(string? url) => IsValidHttpUrl(url);

    public static bool IsValidStartWipUrl(string? url) => IsValidWipActionUrl(url);

    public static bool IsValidAutoAssembleWipUrl(string? url) => IsValidWipActionUrl(url);

    public static bool IsValidCompleteWipUrl(string? url) => IsValidWipActionUrl(url);

    public static bool IsValidWipActionUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        var probe = url.Trim().Replace(WipIdPlaceholder, "0", StringComparison.OrdinalIgnoreCase);
        return IsValidHttpUrl(probe);
    }

    public static bool IsValidHttpUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }

    /// <summary>
    /// Puts the current SN textbox after SerialNumber= without rebuilding the rest of the JSON URL.
    /// SiteName and encoding already in getWipUrl stay as stored. Hyphens in the SN are not escaped.
    /// </summary>
    public static string WithSerialNumber(string getWipUrl, string serialNumber)
    {
        if (!IsValidGetWipUrl(getWipUrl))
        {
            throw new ArgumentException("getWipUrl must be an absolute http or https URL.", nameof(getWipUrl));
        }

        var url = getWipUrl.Trim();
        var encoded = EncodeSerialNumber(serialNumber ?? string.Empty);
        var queryStart = url.IndexOf('?', StringComparison.Ordinal);
        if (queryStart < 0)
        {
            return url + "?SerialNumber=" + encoded;
        }

        var path = url[..queryStart];
        var query = url[(queryStart + 1)..];
        var parts = query.Length == 0 ? [] : query.Split('&');
        var rebuilt = new List<string>(parts.Length + 1);
        var found = false;
        foreach (var part in parts)
        {
            if (part.Length == 0)
            {
                continue;
            }

            var eq = part.IndexOf('=');
            var key = eq < 0 ? part : part[..eq];
            if (string.Equals(UnescapeQueryKey(key), "SerialNumber", StringComparison.OrdinalIgnoreCase))
            {
                rebuilt.Add("SerialNumber=" + encoded);
                found = true;
            }
            else
            {
                rebuilt.Add(part);
            }
        }

        if (!found)
        {
            rebuilt.Add("SerialNumber=" + encoded);
        }

        return path + "?" + string.Join("&", rebuilt);
    }

    /// <summary>
    /// EscapeDataString leaves unreserved characters (A–Z, 0–9, hyphen) as-is, so
    /// S40726-07A02121C-AA stays exactly that. Spaces and slashes are encoded.
    /// </summary>
    public static string EncodeSerialNumber(string serialNumber) =>
        Uri.EscapeDataString(serialNumber ?? string.Empty);

    /// <summary>
    /// Puts the current WipId textbox into a JEMS WIP action URL. Replaces {WipId} (any case).
    /// Digits stay unescaped. Do not log the value.
    /// </summary>
    public static string WithWipId(string wipActionUrl, string wipId)
    {
        if (!IsValidWipActionUrl(wipActionUrl))
        {
            throw new ArgumentException("URL must be an absolute http or https URL with {WipId}.", nameof(wipActionUrl));
        }

        var url = wipActionUrl.Trim();
        var encoded = Uri.EscapeDataString((wipId ?? string.Empty).Trim());
        var index = url.IndexOf(WipIdPlaceholder, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            throw new ArgumentException("URL must contain {WipId}.", nameof(wipActionUrl));
        }

        return url[..index] + encoded + url[(index + WipIdPlaceholder.Length)..];
    }

    /// <summary>
    /// {"wipId":&lt;number if digits, else string&gt;,"resourceName":"screw"}. Do not log.
    /// </summary>
    public static string BuildStartWipBody(string wipId)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            WriteWipId(writer, wipId);
            writer.WriteString("resourceName", StartWipResourceName);
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    /// <summary>
    /// Complete Wip JSON: wipId, isSingleWipMode true, then Screw_N_Torque and
    /// Screw_N_Angle for 1–17. measurementData is the saved value as a string.
    /// Limits are Settings strings. No depth. No resourceName. Do not log.
    /// </summary>
    public static string BuildCompleteWipBody(
        string wipId,
        IReadOnlyList<(double TorqueNm, double AngleDeg)>? screws = null,
        ScrewLimits? limits = null)
    {
        var window = limits ?? ScrewLimits.CreateDefault();
        var torqueLow = FormatTorque(window.TorqueNmMin);
        var torqueHigh = FormatTorque(window.TorqueNmMax);
        var angleLow = FormatAngleLimit(window.AngleDegMin);
        var angleHigh = FormatAngleLimit(window.AngleDegMax);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            WriteWipId(writer, wipId);
            writer.WriteBoolean("isSingleWipMode", true);
            writer.WritePropertyName("measurements");
            writer.WriteStartArray();
            for (var i = 0; i < ScrewOverlayLayout.Count; i++)
            {
                var (torque, angle) = i < (screws?.Count ?? 0) ? screws![i] : (0d, 0d);
                var n = i + 1;
                WriteMeasurement(writer, $"Screw_{n}_Torque", FormatTorque(torque), torqueLow, torqueHigh);
                WriteMeasurement(writer, $"Screw_{n}_Angle", FormatAngle(angle), angleLow, angleHigh);
            }

            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    internal static string FormatTorque(double newtonMetres) =>
        newtonMetres.ToString("0.00", CultureInfo.InvariantCulture);

    internal static string FormatAngle(double degrees) =>
        degrees.ToString("0.##", CultureInfo.InvariantCulture);

    internal static string FormatAngleLimit(double degrees) =>
        degrees.ToString("0.0", CultureInfo.InvariantCulture);

    private static void WriteMeasurement(
        Utf8JsonWriter writer,
        string label,
        string data,
        string lowerLimit,
        string upperLimit)
    {
        writer.WriteStartObject();
        writer.WriteString("measurementLabel", label);
        writer.WriteString("measurementData", data);
        writer.WriteBoolean("failOnLimits", true);
        writer.WriteString("lowerLimit", lowerLimit);
        writer.WriteString("upperLimit", upperLimit);
        writer.WriteEndObject();
    }

    private static void WriteWipId(Utf8JsonWriter writer, string wipId)
    {
        var trimmed = (wipId ?? string.Empty).Trim();
        if (long.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out var numeric))
        {
            writer.WriteNumber("wipId", numeric);
        }
        else
        {
            writer.WriteString("wipId", trimmed);
        }
    }

    private static string UnescapeQueryKey(string key)
    {
        try
        {
            return Uri.UnescapeDataString(key);
        }
        catch (UriFormatException)
        {
            return key;
        }
    }

    public IReadOnlyList<string> Validate()
    {
        var errors = new List<string>();
        if (!IsValidSignInUrl(SignInUrl))
        {
            errors.Add("signInUrl must be an absolute http or https URL.");
        }

        if (!IsValidGetWipUrl(GetWipUrl))
        {
            errors.Add("getWipUrl must be an absolute http or https URL.");
        }

        if (!IsValidStartWipUrl(StartWipUrl))
        {
            errors.Add("startWipUrl must be an absolute http or https URL with {WipId}.");
        }

        if (!IsValidAutoAssembleWipUrl(AutoAssembleWipUrl))
        {
            errors.Add("autoAssembleWipUrl must be an absolute http or https URL with {WipId}.");
        }

        if (!IsValidCompleteWipUrl(CompleteWipUrl))
        {
            errors.Add("completeWipUrl must be an absolute http or https URL with {WipId}.");
        }

        return errors;
    }
}
