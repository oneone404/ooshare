using HostPC.Core.Models;

namespace HostPC.Core.Interfaces;

/// <summary>
/// Service phat hien cac LDPlayer instance dang chay.
/// </summary>
public interface IInstanceDiscovery
{
    /// <summary>
    /// Quet va tra ve danh sach tat ca LD instance dang chay.
    /// </summary>
    Task<List<InstanceInfo>> ScanInstancesAsync(CancellationToken ct = default);

    /// <summary>
    /// Bat dau auto-refresh (polling).
    /// </summary>
    /// <param name="intervalMs">Khoang cach giua moi lan quet (ms).</param>
    Task StartAutoRefreshAsync(int intervalMs = 3000, CancellationToken ct = default);

    /// <summary>
    /// Dung auto-refresh.
    /// </summary>
    void StopAutoRefresh();

    /// <summary>
    /// Event khi danh sach instance thay doi.
    /// </summary>
    event EventHandler<List<InstanceInfo>>? InstancesChanged;
}
