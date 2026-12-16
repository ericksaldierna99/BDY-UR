namespace UrHmi.Tools.Jems;

public sealed record JemsConfiguration(
    string User,
    string Password,
    string SignInUrl,
    string GetWipUrl,
    string RouteStep)
{
    public const string FileName = "jems.json";

    public const string DefaultSignInUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/user/signin";

    public const string DefaultGetWipUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=";

    public const string DefaultRouteStep = "SCREW ASSY 10";

    public JemsConfiguration(string user, string password, string signInUrl)
        : this(user, password, signInUrl, DefaultGetWipUrl, DefaultRouteStep)
    {
    }

    public JemsConfiguration(string user, string password, string signInUrl, string getWipUrl)
        : this(user, password, signInUrl, getWipUrl, DefaultRouteStep)
    {
    }

    public static JemsConfiguration CreateDefault() =>
        new(string.Empty, string.Empty, DefaultSignInUrl, DefaultGetWipUrl, DefaultRouteStep);

    public static bool IsValidSignInUrl(string? url) => IsValidHttpUrl(url);

    public static bool IsValidGetWipUrl(string? url) => IsValidHttpUrl(url);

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

        return errors;
    }
}
