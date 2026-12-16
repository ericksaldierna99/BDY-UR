namespace UrHmi.Tools.Jems;

/// <summary>
/// Returns a local stub token so Sign In can fill the token box.
/// Does not call a network. Does not invent a JEMS host or credentials.
/// </summary>
public sealed class StubJemsAuthClient : IJemsAuthClient
{
    public const string Token = "jems-stub-token";

    public Task<string> SignInAsync(
        string user,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = user;
        _ = password;
        return Task.FromResult(Token);
    }
}
