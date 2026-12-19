using UrHmi.Domain.Process;

namespace UrHmi.Tools.Jems;

internal sealed class NullJemsAuthClient : IJemsAuthClient
{
    public static readonly NullJemsAuthClient Instance = new();

    public Task<JemsHttpResult> SignInAsync(
        string user,
        string password,
        string signInUrl,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = user;
        _ = password;
        _ = signInUrl;
        return Task.FromResult(new JemsHttpResult(0, string.Empty));
    }

    public Task<JemsHttpResult> GetWipInformationAsync(
        string getWipUrl,
        string serialNumber,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = getWipUrl;
        _ = serialNumber;
        _ = userToken;
        return Task.FromResult(new JemsHttpResult(0, string.Empty));
    }

    public Task<JemsHttpResult> StartWipAsync(
        string startWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = startWipUrl;
        _ = wipId;
        _ = userToken;
        return Task.FromResult(new JemsHttpResult(0, string.Empty));
    }

    public Task<JemsHttpResult> AutoAssembleWipAsync(
        string autoAssembleWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = autoAssembleWipUrl;
        _ = wipId;
        _ = userToken;
        return Task.FromResult(new JemsHttpResult(0, string.Empty));
    }

    public Task<JemsHttpResult> CompleteWipAsync(
        string completeWipUrl,
        string wipId,
        string userToken,
        IReadOnlyList<(double TorqueNm, double AngleDeg)>? screws = null,
        ScrewLimits? limits = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = completeWipUrl;
        _ = wipId;
        _ = userToken;
        _ = screws;
        _ = limits;
        return Task.FromResult(new JemsHttpResult(0, string.Empty));
    }
}
