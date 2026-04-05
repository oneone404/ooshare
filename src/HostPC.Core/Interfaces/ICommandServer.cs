namespace HostPC.Core.Interfaces;

/// <summary>
/// Command server (WebSocket) nhan lenh tu client.
/// </summary>
public interface ICommandServer
{
    /// <summary>
    /// Bat dau server.
    /// </summary>
    Task StartAsync(int port = 9900, CancellationToken ct = default);

    /// <summary>
    /// Dung server.
    /// </summary>
    Task StopAsync();

    /// <summary>
    /// Server dang chay khong.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// So client dang ket noi.
    /// </summary>
    int ConnectedClients { get; }
}
