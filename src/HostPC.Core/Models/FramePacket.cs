namespace HostPC.Core.Models;

/// <summary>
/// Goi frame tu capture engine.
/// </summary>
public class FramePacket
{
    /// <summary>
    /// Instance ID cua frame nay.
    /// </summary>
    public string InstanceId { get; set; } = string.Empty;

    /// <summary>
    /// Chieu rong frame (pixels).
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// Chieu cao frame (pixels).
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    /// Timestamp khi capture.
    /// </summary>
    public long Timestamp { get; set; }

    /// <summary>
    /// Index cua frame (tang dan).
    /// </summary>
    public long FrameIndex { get; set; }

    /// <summary>
    /// Du lieu pixel (BGRA format).
    /// </summary>
    public byte[] PixelData { get; set; } = [];

    /// <summary>
    /// Stride (bytes per row).
    /// </summary>
    public int Stride { get; set; }

    /// <summary>
    /// Frame nay chi la dirty rect (vung thay doi) hay full frame.
    /// </summary>
    public bool IsDirtyRect { get; set; }

    /// <summary>
    /// Reset frame de tai su dung (object pooling).
    /// </summary>
    public void Reset()
    {
        InstanceId = string.Empty;
        Width = 0;
        Height = 0;
        Timestamp = 0;
        FrameIndex = 0;
        PixelData = [];
        Stride = 0;
        IsDirtyRect = false;
    }
}
