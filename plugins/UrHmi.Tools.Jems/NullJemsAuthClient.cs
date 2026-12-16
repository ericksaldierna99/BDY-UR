namespace UrHmi.Tools.Jems;

internal sealed class NullJemsAuthClient : IJemsAuthClient
{
    public static readonly NullJemsAuthClient Instance = new();

    public Task<string> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = user;
        _ = password;
        _ = signInUrl;
        return Task.FromResult(string.Empty);
    }
}
