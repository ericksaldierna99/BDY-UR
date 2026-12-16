namespace UrHmi.Tools.Jems;

public sealed record JemsConfiguration(string User, string Password, string SignInUrl)
{
    public const string FileName = "jems.json";

    public const string DefaultSignInUrl =
        "https://stp012-stg.jemsms.corp.jabil.org/api-external-api/api/user/signin";

    public static JemsConfiguration CreateDefault() =>
        new(string.Empty, string.Empty, DefaultSignInUrl);

    public static bool IsValidSignInUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);
    }

    public IReadOnlyList<string> Validate()
    {
        if (IsValidSignInUrl(SignInUrl))
        {
            return [];
        }

        return ["signInUrl must be an absolute http or https URL."];
    }
}
