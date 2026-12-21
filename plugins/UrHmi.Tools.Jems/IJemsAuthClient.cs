using UrHmi.Domain.Process;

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
    /// GET GetWipInformationBySerialNumber with Cookie UserToken=&lt;parsed Sign In field&gt;, unquoted.
    /// Path /, domain = JEMS host. No HTTP Basic Auth.
    /// </summary>
    Task<JemsHttpResult> GetWipInformationAsync(
        string getWipUrl,
        string serialNumber,
        string userToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// POST startWipUrl with {WipId} substituted. Cookie UserToken like Get info. No HTTP Basic Auth.
    /// Body is {"wipId":&lt;digits as number else string&gt;,"resourceName":"screw"}.
    /// </summary>
    Task<JemsHttpResult> StartWipAsync(
        string startWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// POST autoAssembleWipUrl with {WipId} substituted. Cookie UserToken like Get info. No HTTP Basic Auth.
    /// No request body.
    /// </summary>
    Task<JemsHttpResult> AutoAssembleWipAsync(
        string autoAssembleWipUrl,
        string wipId,
        string userToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// POST completeWipUrl with {WipId} substituted. Cookie UserToken like Get info. No HTTP Basic Auth.
    /// Body is wipId, isSingleWipMode true, and Screw_N_Torque / Screw_N_Angle for 1–17.
    /// </summary>
    Task<JemsHttpResult> CompleteWipAsync(
        string completeWipUrl,
        string wipId,
        string userToken,
        IReadOnlyList<(double TorqueNm, double AngleDeg)>? screws = null,
        ScrewLimits? limits = null,
        CancellationToken cancellationToken = default);
}

public sealed record JemsHttpResult(int StatusCode, string Body)
{
    public bool Succeeded => StatusCode is >= 200 and < 300;
}
