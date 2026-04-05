namespace HostPC.Core.Interfaces;

/// <summary>
/// Diagnostics service - thu thap metrics va thong ke.
/// </summary>
public interface IDiagnostics
{
    /// <summary>
    /// Ghi nhan 1 metric.
    /// </summary>
    void Record(string metricName, double value);

    /// <summary>
    /// Lay gia tri moi nhat cua metric.
    /// </summary>
    double GetLatest(string metricName);

    /// <summary>
    /// Lay trung binh cua metric trong N mau gan nhat.
    /// </summary>
    double GetAverage(string metricName, int sampleCount = 30);

    /// <summary>
    /// Lay tat ca metrics hien tai (snapshot).
    /// </summary>
    Dictionary<string, double> GetAllLatest();

    /// <summary>
    /// Event khi metrics cap nhat (de UI refresh).
    /// </summary>
    event EventHandler<Dictionary<string, double>>? MetricsUpdated;
}

/// <summary>
/// Cac ten metric chuan.
/// </summary>
public static class MetricNames
{
    public const string CaptureFps = "capture.fps";
    public const string CaptureLatencyMs = "capture.latency_ms";
    public const string FrameDropped = "frame.dropped";
    public const string FrameQueued = "frame.queued";
    public const string AdbLatencyMs = "adb.latency_ms";
    public const string AdbErrors = "adb.errors";
    public const string MemoryMb = "system.memory_mb";
    public const string CpuPercent = "system.cpu_percent";
    public const string ActiveInstances = "system.active_instances";
    public const string WsClients = "ws.connected_clients";
}
