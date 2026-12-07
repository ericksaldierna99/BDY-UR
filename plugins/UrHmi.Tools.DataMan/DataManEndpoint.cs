using System.Net.Sockets;

namespace UrHmi.Tools.DataMan;

/// <summary>
/// TCP Telnet endpoint (default port 23) and Open() error text.
/// Host stays empty until the cell DataMan IP is provided.
/// </summary>
internal static class DataManEndpoint
{
    public static string DescribeOpenFailure(DataManConfiguration configuration, Exception exception)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(exception);
        if (string.IsNullOrWhiteSpace(configuration.Host))
        {
            return "DataMan host is not set. Enter the IP in Settings when it is provided. Default TCP port is 23 (Telnet).";
        }

        var endpoint = configuration.EndpointDisplay;
        return exception switch
        {
            SocketException se => $"{endpoint} TCP open failed: {se.Message}",
            TimeoutException => $"{endpoint} TCP connect timed out.",
            IOException => $"{endpoint} TCP open failed: {exception.Message}",
            ArgumentException => $"{endpoint} is not a usable TCP name: {exception.Message}",
            InvalidOperationException => $"{endpoint} is not connected: {exception.Message}",
            _ => $"{endpoint} TCP open failed ({exception.GetType().Name}): {exception.Message}"
        };
    }
}
