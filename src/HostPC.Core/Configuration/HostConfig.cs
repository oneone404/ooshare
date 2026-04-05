namespace HostPC.Core.Configuration;

/// <summary>
/// Cau hinh toan cuc cho Host PC.
/// </summary>
public class HostConfig
{
    /// <summary>
    /// Duong dan den thu muc LDPlayer.
    /// </summary>
    public string LdPlayerPath { get; set; } = @"C:\LDPlayer\LDPlayer9";

    /// <summary>
    /// Duong dan den adb.exe (thuong nam trong thu muc LDPlayer).
    /// </summary>
    public string AdbPath { get; set; } = @"C:\LDPlayer\LDPlayer9\adb.exe";

    /// <summary>
    /// Khoang cach auto-refresh instances (ms).
    /// </summary>
    public int AutoRefreshIntervalMs { get; set; } = 3000;

    /// <summary>
    /// FPS cho preview mode.
    /// </summary>
    public int PreviewFps { get; set; } = 3;

    /// <summary>
    /// FPS cho active mode.
    /// </summary>
    public int ActiveFps { get; set; } = 30;

    /// <summary>
    /// Kich thuoc ring buffer (so frame).
    /// </summary>
    public int FrameBufferSize { get; set; } = 5;

    /// <summary>
    /// ADB command timeout (ms).
    /// </summary>
    public int AdbTimeoutMs { get; set; } = 3000;

    /// <summary>
    /// So lan retry ADB truoc khi danh dau loi.
    /// </summary>
    public int AdbMaxRetries { get; set; } = 3;

    /// <summary>
    /// Port cua WebSocket command server.
    /// </summary>
    public int CommandServerPort { get; set; } = 9900;

    /// <summary>
    /// Khoang cach health check (ms).
    /// </summary>
    public int HealthCheckIntervalMs { get; set; } = 5000;

    /// <summary>
    /// Bat/tat Watchdog.
    /// </summary>
    public bool WatchdogEnabled { get; set; } = true;

    /// <summary>
    /// Bat/tat tu dong khoi dong nha may (Treo Game).
    /// </summary>
    public bool AutoLaunchEnabled { get; set; } = false;

    /// <summary>
    /// Danh sach cac LD index se duoc khoi dong cung Windows.
    /// </summary>
    public string AutoLaunchIndexes { get; set; } = "";

    // --- SaaS CLOUD CREDENTIALS ---
    public string SaaSUsername { get; set; } = "";
    public string SaaSPassword { get; set; } = "";
}
