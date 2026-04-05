namespace HostPC.Core.Interfaces;

/// <summary>
/// Watchdog giam sat va tu phuc hoi cac module.
/// </summary>
public interface IWatchdog
{
    /// <summary>
    /// Bat dau giam sat.
    /// </summary>
    Task StartAsync(CancellationToken ct = default);

    /// <summary>
    /// Dung giam sat.
    /// </summary>
    Task StopAsync();

    /// <summary>
    /// Kiem tra suc khoe cua tat ca module ngay lap tuc.
    /// </summary>
    Task<HealthReport> CheckHealthAsync(CancellationToken ct = default);

    /// <summary>
    /// Watchdog dang chay khong.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Event khi phat hien loi va dang xu ly.
    /// </summary>
    event EventHandler<WatchdogEvent>? OnEvent;
}

/// <summary>
/// Bao cao suc khoe tong the.
/// </summary>
public class HealthReport
{
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
    public bool IsHealthy { get; init; }
    public List<ModuleHealth> Modules { get; init; } = [];
}

public class ModuleHealth
{
    public string ModuleName { get; init; } = string.Empty;
    public bool IsHealthy { get; init; }
    public string? ErrorMessage { get; init; }
}

public class WatchdogEvent : EventArgs
{
    public string ModuleName { get; init; } = string.Empty;
    public WatchdogAction Action { get; init; }
    public string Message { get; init; } = string.Empty;
}

public enum WatchdogAction
{
    HealthCheckFailed,
    ModuleRestarting,
    ModuleRestarted,
    AdbReconnecting,
    AdbReconnected,
    CaptureFailover,
    CaptureRestored
}
