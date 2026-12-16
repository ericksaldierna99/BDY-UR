namespace UrHmi.Tools.Jems;

public interface IJemsAuthClient
{
    /// <summary>GET Sign In with HTTP Basic Auth. Does not send a UserToken cookie.</summary>
    Task<JemsHttpResult> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// GET GetWipInformationBySerialNumber with cookie name UserToken (path /, domain = host).
    /// Value is the Sign In body, URI-encoded so CookieContainer accepts it. No HTTP Basic Auth.
    /// </summary>
    Task<JemsHttpResult> GetWipInformationAsync(
        string getWipUrl,
        string serialNumber,
        string userToken,
        CancellationToken cancellationToken = default);
}

public sealed record JemsHttpResult(int StatusCode, string Body)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;
}
