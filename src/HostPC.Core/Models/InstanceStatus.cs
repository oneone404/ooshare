namespace HostPC.Core.Models;

/// <summary>
/// Trang thai cua mot instance trong Registry.
/// </summary>
public enum InstanceStatus
{
    /// <summary>
    /// Vua phat hien, chua xac nhan day du.
    /// </summary>
    Discovered,

    /// <summary>
    /// Online va san sang.
    /// </summary>
    Online,

    /// <summary>
    /// Da mat ket noi.
    /// </summary>
    Offline,

    /// <summary>
    /// Dang duoc chon lam active (fps cao).
    /// </summary>
    Selected,

    /// <summary>
    /// Dang duoc stream.
    /// </summary>
    Streaming,

    /// <summary>
    /// Chi hien preview (fps thap).
    /// </summary>
    PreviewOnly,

    /// <summary>
    /// Co loi ADB.
    /// </summary>
    AdbError,

    /// <summary>
    /// Co loi capture.
    /// </summary>
    CaptureError
}
