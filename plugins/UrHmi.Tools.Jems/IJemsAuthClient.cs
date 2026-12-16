namespace UrHmi.Tools.Jems;

/// <summary>
/// Sign-in client for JEMS. Live HTTP comes later; this plugin ships a stub.
/// Do not put a JEMS base URL here.
/// </summary>
public interface IJemsAuthClient
{
    Task<string> SignInAsync(string user, string password, CancellationToken cancellationToken = default);
}
