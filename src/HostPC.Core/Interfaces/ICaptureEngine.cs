using HostPC.Core.Models;

namespace HostPC.Core.Interfaces;

/// <summary>
/// Engine capture hinh tu window cua LDPlayer (DXGI / PrintWindow).
/// </summary>
public interface ICaptureEngine
{
    /// <summary>
    /// Bat dau capture cho 1 instance.
    /// </summary>
    Task StartCaptureAsync(string instanceId, CancellationToken ct = default);

    /// <summary>
    /// Dung capture cho 1 instance.
    /// </summary>
    Task StopCaptureAsync(string instanceId);

    /// <summary>
    /// Tam dung capture (giu resource nhung khong lay frame).
    /// </summary>
    void PauseCapture(string instanceId);

    /// <summary>
    /// Tiep tuc capture sau khi pause.
    /// </summary>
    void ResumeCapture(string instanceId);

    /// <summary>
    /// Lay frame moi nhat cua instance.
    /// </summary>
    FramePacket? GetLatestFrame(string instanceId);

    /// <summary>
    /// Dat FPS cho instance (active mode vs preview mode).
    /// </summary>
    void SetTargetFps(string instanceId, int fps);

    /// <summary>
    /// Kiem tra capture dang hoat dong cho instance.
    /// </summary>
    bool IsCapturing(string instanceId);

    /// <summary>
    /// Event khi co frame moi.
    /// </summary>
    event EventHandler<FramePacket>? FrameReady;
}

/// <summary>
/// Capture mode (anh huong FPS target).
/// </summary>
public enum CaptureMode
{
    /// <summary>
    /// FPS thap (2-5 fps) cho preview thumbnail.
    /// </summary>
    Preview = 0,

    /// <summary>
    /// FPS cao (30-60 fps) cho active instance.
    /// </summary>
    Active = 1
}
