namespace UrHmi.Tools.Jems;

public sealed record JemsConfiguration(string User, string Password, string SignInUrl, string GetWipUrl)
{
    public const string FileName = "jems.json";

    public const string DefaultSignInUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/user/signin";

    public const string DefaultGetWipUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/Wips/GetWipInformationBySerialNumber?SiteName=St.%20Petersburg&SerialNumber=";

    public JemsConfiguration(string user, string password, string signInUrl)
        : this(user, password, signInUrl, DefaultGetWipUrl)
    {
    }

    public static JemsConfiguration CreateDefault() =>
        new(string.Empty, string.Empty, DefaultSignInUrl, DefaultGetWipUrl);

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
    /// Sets or replaces SerialNumber from TestSn. SiteName and other query keys stay as stored in JSON.
    /// </summary>
    public static string WithSerialNumber(string getWipUrl, string serialNumber)
    {
        if (!IsValidGetWipUrl(getWipUrl))
        {
            throw new ArgumentException("getWipUrl must be an absolute http or https URL.", nameof(getWipUrl));
        }

        var uri = new Uri(getWipUrl.Trim(), UriKind.Absolute);
        var query = uri.Query.TrimStart('?');
        var rebuilt = new List<string>();
        var found = false;
        if (query.Length > 0)
        {
            foreach (var part in query.Split('&'))
            {
                if (part.Length == 0)
                {
                    continue;
                }

                var eq = part.IndexOf('=');
                var key = eq < 0 ? part : part[..eq];
                if (string.Equals(Uri.UnescapeDataString(key), "SerialNumber", StringComparison.OrdinalIgnoreCase))
                {
                    rebuilt.Add("SerialNumber=" + Uri.EscapeDataString(serialNumber ?? string.Empty));
                    found = true;
                }
                else
                {
                    rebuilt.Add(part);
                }
            }
        }

        if (!found)
        {
            rebuilt.Add("SerialNumber=" + Uri.EscapeDataString(serialNumber ?? string.Empty));
        }

        return uri.GetLeftPart(UriPartial.Path) + "?" + string.Join("&", rebuilt);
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
