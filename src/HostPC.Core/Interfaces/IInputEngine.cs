namespace HostPC.Core.Interfaces;

/// <summary>
/// Engine dieu khien input qua ADB (persistent session).
/// </summary>
public interface IInputEngine
{
    /// <summary>
    /// Tap tai toa do (x, y) tren instance.
    /// </summary>
    Task<bool> TapAsync(string instanceId, int x, int y, CancellationToken ct = default);

    /// <summary>
    /// Swipe tu (x1,y1) den (x2,y2) trong khoang duration ms.
    /// </summary>
    Task<bool> SwipeAsync(string instanceId, int x1, int y1, int x2, int y2, int durationMs = 300, CancellationToken ct = default);

    Task<bool> MouseDownAsync(string instanceId, int x, int y, CancellationToken ct = default);
    Task<bool> MouseMoveAsync(string instanceId, int x, int y, CancellationToken ct = default);
    Task<bool> MouseUpAsync(string instanceId, int x, int y, CancellationToken ct = default);

    /// <summary>
    /// Gui key event.
    /// </summary>
    Task<bool> KeyEventAsync(string instanceId, int keyCode, CancellationToken ct = default);

    Task<bool> TextInputAsync(string instanceId, string text, CancellationToken ct = default);

    /// <summary>
    /// Nhan Back.
    /// </summary>
    Task<bool> BackAsync(string instanceId, CancellationToken ct = default);

    /// <summary>
    /// Nhan Home.
    /// </summary>
    Task<bool> HomeAsync(string instanceId, CancellationToken ct = default);

    /// <summary>
    /// Kiem tra ADB connection con song khong.
    /// </summary>
    Task<bool> IsConnectedAsync(string instanceId, CancellationToken ct = default);

    /// <summary>
    /// Mo persistent ADB session cho instance.
    /// </summary>
    Task<bool> OpenSessionAsync(string instanceId, CancellationToken ct = default);

    /// <summary>
    /// Dong session cua instance.
    /// </summary>
    Task CloseSessionAsync(string instanceId);

    /// <summary>
    /// Dong tat ca sessions.
    /// </summary>
    Task CloseAllSessionsAsync();
}
