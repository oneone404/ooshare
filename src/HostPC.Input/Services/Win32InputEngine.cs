using System.Runtime.InteropServices;
using HostPC.Core.Interfaces;
using HostPC.Core.Logging;

namespace HostPC.Input.Services;

public class Win32InputEngine : IInputEngine
{
    private readonly HostLogger _logger = HostLogger.Instance;
    private readonly IInstanceRegistry _registry;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern nint FindWindowEx(nint parentHandle, nint childAfter, string className, string? windowTitle);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint hWnd, uint Msg, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, nuint dwExtraInfo);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hWnd);

    private const uint KEYEVENTF_KEYUP = 0x0002;

    private const uint WM_MOUSEMOVE = 0x0200;
    private const uint WM_LBUTTONDOWN = 0x0201;
    private const uint WM_LBUTTONUP = 0x0202;
    private const uint WM_KEYDOWN = 0x0100;
    private const uint WM_KEYUP = 0x0101;
    private const uint WM_CHAR = 0x0102;
    private const int MK_LBUTTON = 0x0001;

    public Win32InputEngine(IInstanceRegistry registry)
    {
        _registry = registry;
    }

    private nint MakeLParam(int x, int y) => (nint)((y << 16) | (x & 0xFFFF));

    private nint GetTargetHwnd(string instanceId)
    {
        var inst = _registry.GetById(instanceId);
        if (inst == null || inst.HwndLong == 0) return nint.Zero;

        nint hWnd = (nint)inst.HwndLong;
        nint hRender = FindWindowEx(hWnd, nint.Zero, "RenderWindow", null);
        return hRender != nint.Zero ? hRender : hWnd;
    }

    public Task<bool> TapAsync(string instanceId, int x, int y, CancellationToken ct = default)
    {
        nint hWnd = GetTargetHwnd(instanceId);
        if (hWnd == nint.Zero) return Task.FromResult(false);

        nint lParam = MakeLParam(x, y);
        PostMessage(hWnd, WM_LBUTTONDOWN, MK_LBUTTON, lParam);
        PostMessage(hWnd, WM_LBUTTONUP, 0, lParam);
        
        return Task.FromResult(true);
    }

    public async Task<bool> SwipeAsync(string instanceId, int x1, int y1, int x2, int y2, int durationMs = 300, CancellationToken ct = default)
    {
        nint hWnd = GetTargetHwnd(instanceId);
        if (hWnd == nint.Zero) return false;

        int steps = durationMs / 15; // 60Hz update rate cho rieng thao tac vuot
        if (steps < 1) steps = 1;

        PostMessage(hWnd, WM_LBUTTONDOWN, MK_LBUTTON, MakeLParam(x1, y1));
        
        for (int i = 0; i <= steps; i++)
        {
            int currX = x1 + (x2 - x1) * i / steps;
            int currY = y1 + (y2 - y1) * i / steps;
            PostMessage(hWnd, WM_MOUSEMOVE, MK_LBUTTON, MakeLParam(currX, currY));
            await Task.Delay(15, ct);
        }
        
        PostMessage(hWnd, WM_LBUTTONUP, 0, MakeLParam(x2, y2));
        return true;
    }

    public Task<bool> MouseDownAsync(string instanceId, int x, int y, CancellationToken ct = default)
    {
        nint hWnd = GetTargetHwnd(instanceId);
        if (hWnd == nint.Zero) return Task.FromResult(false);
        PostMessage(hWnd, WM_LBUTTONDOWN, MK_LBUTTON, MakeLParam(x, y));
        return Task.FromResult(true);
    }

    public Task<bool> MouseMoveAsync(string instanceId, int x, int y, CancellationToken ct = default)
    {
        nint hWnd = GetTargetHwnd(instanceId);
        if (hWnd == nint.Zero) return Task.FromResult(false);
        PostMessage(hWnd, WM_MOUSEMOVE, MK_LBUTTON, MakeLParam(x, y));
        return Task.FromResult(true);
    }

    public Task<bool> MouseUpAsync(string instanceId, int x, int y, CancellationToken ct = default)
    {
        nint hWnd = GetTargetHwnd(instanceId);
        if (hWnd == nint.Zero) return Task.FromResult(false);
        PostMessage(hWnd, WM_LBUTTONUP, 0, MakeLParam(x, y));
        return Task.FromResult(true);
    }

    public Task<bool> KeyEventAsync(string instanceId, int keyCode, CancellationToken ct = default)
    {
        nint hWnd = GetTargetHwnd(instanceId);
        if (hWnd == nint.Zero) return Task.FromResult(false);

        // Convert ADB KeyCode tu Web -> Windows Virtual Key
        int vkCode = 0;
        switch(keyCode) {
            case 66: vkCode = 0x0D; break; // Enter (ADB 66) -> VK_RETURN (Win32 0x0D)
            case 67: vkCode = 0x08; break; // Backspace (ADB 67) -> VK_BACK (Win32 0x08)
            case 112: vkCode = 0x2E; break; // Delete -> VK_DELETE
            case 111: vkCode = 0x1B; break; // Escape -> VK_ESCAPE
            case 19: vkCode = 0x26; break; // Up
            case 20: vkCode = 0x28; break; // Down
            case 21: vkCode = 0x25; break; // Left
            case 22: vkCode = 0x27; break; // Right
            case 61: vkCode = 0x09; break; // Tab
            case 3: vkCode = 0x24; break; // Home -> VK_HOME
            case 4: vkCode = 0x1B; break; // Back -> VK_ESCAPE

            // === TO HOP PHIM CTRL (dung keybd_event de cap nhat keyboard state) ===
            case 1001: // Ctrl+A (Chon tat ca)
                SetForegroundWindow(hWnd);
                Thread.Sleep(30);
                keybd_event(0x11, 0, 0, 0); // Ctrl down
                keybd_event(0x41, 0, 0, 0); // A down
                keybd_event(0x41, 0, KEYEVENTF_KEYUP, 0); // A up
                keybd_event(0x11, 0, KEYEVENTF_KEYUP, 0); // Ctrl up
                return Task.FromResult(true);
            case 1002: // Ctrl+C (Sao chep)
                SetForegroundWindow(hWnd);
                Thread.Sleep(30);
                keybd_event(0x11, 0, 0, 0); // Ctrl down
                keybd_event(0x43, 0, 0, 0); // C down
                keybd_event(0x43, 0, KEYEVENTF_KEYUP, 0); // C up
                keybd_event(0x11, 0, KEYEVENTF_KEYUP, 0); // Ctrl up
                return Task.FromResult(true);
        }

        if (vkCode != 0)
        {
            // Mot so emulator tu nhan doi su kien neu nhan ca DOWN/UP qua nhanh.
            // Chi gui WM_KEYDOWN la du de thuc thi lenh nhay (nhu Backspace/Enter).
            PostMessage(hWnd, WM_KEYDOWN, vkCode, 0);
            return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    public Task<bool> TextInputAsync(string instanceId, string text, CancellationToken ct = default)
    {
        nint hWnd = GetTargetHwnd(instanceId);
        if (hWnd == nint.Zero) return Task.FromResult(false);

        // Gui thang chu cai vao tien trinh window
        foreach (char c in text)
        {
            PostMessage(hWnd, WM_CHAR, (nint)c, 0);
        }
        return Task.FromResult(true);
    }

    public Task<bool> BackAsync(string instanceId, CancellationToken ct = default) => KeyEventAsync(instanceId, 4, ct);
    public Task<bool> HomeAsync(string instanceId, CancellationToken ct = default) => KeyEventAsync(instanceId, 3, ct);

    public Task<bool> IsConnectedAsync(string instanceId, CancellationToken ct = default) => Task.FromResult(true);
    public Task<bool> OpenSessionAsync(string instanceId, CancellationToken ct = default) => Task.FromResult(true);
    public Task CloseSessionAsync(string instanceId) => Task.CompletedTask;
    public Task CloseAllSessionsAsync() => Task.CompletedTask;
}
