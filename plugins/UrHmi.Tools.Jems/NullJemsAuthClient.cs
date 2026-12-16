namespace UrHmi.Tools.Jems;

internal sealed class NullJemsAuthClient : IJemsAuthClient
{
    public static readonly NullJemsAuthClient Instance = new();

    public Task<string> SignInAsync(
        string user,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(string.Empty);
    }
}
