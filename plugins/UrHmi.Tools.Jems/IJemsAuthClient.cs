namespace UrHmi.Tools.Jems;

public interface IJemsAuthClient
{
    Task<string> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default);
}
