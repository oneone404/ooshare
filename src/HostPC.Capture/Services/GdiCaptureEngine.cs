using System.Collections.Concurrent;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using HostPC.Core.Interfaces;
using HostPC.Core.Logging;
using HostPC.Core.Models;
using HostPC.Capture.Helpers;

namespace HostPC.Capture.Services;

public class GdiCaptureEngine : ICaptureEngine, IDisposable
{
    private readonly HostLogger _logger = HostLogger.Instance;
    private readonly IInstanceRegistry _registry;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _captureSessions = new();
    private readonly ConcurrentDictionary<string, FramePacket> _latestFrames = new();
    private readonly ConcurrentDictionary<string, int> _targetFps = new();

    public event EventHandler<FramePacket>? FrameReady;

    public GdiCaptureEngine(IInstanceRegistry registry)
    {
        _registry = registry;
    }

    public Task StartCaptureAsync(string instanceId, CancellationToken ct = default)
    {
        if (_captureSessions.ContainsKey(instanceId)) return Task.CompletedTask;

        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _captureSessions[instanceId] = cts;

        // Chạy vòng lặp capture cho instance này trên luồng riêng
        Task.Run(() => CaptureLoop(instanceId, cts.Token), cts.Token);

        _logger.Info("Capture", $"Da bat dau capture cho instance {instanceId}");
        return Task.CompletedTask;
    }

    public Task StopCaptureAsync(string instanceId)
    {
        if (_captureSessions.TryRemove(instanceId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
        }
        return Task.CompletedTask;
    }

    private async Task CaptureLoop(string instanceId, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var instance = _registry.GetById(instanceId);
            if (instance != null && instance.Hwnd != nint.Zero)
            {
                var packet = CaptureWindow(instance);
                if (packet != null)
                {
                    _latestFrames[instanceId] = packet;
                    FrameReady?.Invoke(this, packet);
                }
            }

            // Tốc độ Frame
            int fps = _targetFps.TryGetValue(instanceId, out var f) ? f : 5; // Mặc định 5 FPS
            int delay = 1000 / Math.Max(1, fps);
            await Task.Delay(delay, ct);
        }
    }

    private FramePacket? CaptureWindow(InstanceInfo instance)
    {
        nint hWnd = instance.Hwnd;

        // Tìm cửa sổ con RenderWindow (Đây chính là màn hình Android thực sự)
        nint hRender = HostPC.Discovery.Helpers.WinApi.FindWindowEx(hWnd, nint.Zero, "RenderWindow", null!);
        
        // Nếu tìm thấy, ta capture cửa sổ con này. Nếu không thì dùng hWnd gốc làm fallback
        nint hTarget = (hRender != nint.Zero) ? hRender : hWnd;

        // Lấy kích thước Client area của Target
        HostPC.Discovery.Helpers.WinApi.RECT clientRect;
        HostPC.Discovery.Helpers.WinApi.GetClientRect(hTarget, out clientRect);

        int width = clientRect.Right - clientRect.Left;
        int height = clientRect.Bottom - clientRect.Top;

        if (width <= 0 || height <= 0) return null;

        nint hdcSrc = GdiApi.GetDC(hTarget); 
        nint hdcDest = GdiApi.CreateCompatibleDC(hdcSrc);
        nint hBitmap = GdiApi.CreateCompatibleBitmap(hdcSrc, width, height);
        nint hOld = GdiApi.SelectObject(hdcDest, hBitmap);

        bool success = GdiApi.BitBlt(hdcDest, 0, 0, width, height, hdcSrc, 0, 0, GdiApi.SRCCOPY);
        
        if (!success)
        {
            success = GdiApi.PrintWindow(hTarget, hdcDest, GdiApi.PW_CLIENTONLY);
        }
        
        FramePacket? packet = null;

        if (success)
        {
            int stride = width * 4;
            byte[] pixelData = new byte[stride * height];
            
            using (var bmp = Image.FromHbitmap(hBitmap))
            {
                var data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                Marshal.Copy(data.Scan0, pixelData, 0, pixelData.Length);
                bmp.UnlockBits(data);
            }

            packet = new FramePacket
            {
                InstanceId = instance.InstanceId,
                Width = width,
                Height = height,
                Timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds(),
                PixelData = pixelData,
                Stride = stride
            };
        }

        GdiApi.SelectObject(hdcDest, hOld);
        GdiApi.DeleteObject(hBitmap);
        GdiApi.DeleteDC(hdcDest);
        GdiApi.ReleaseDC(hTarget, hdcSrc);

        return packet;
    }

    public void SetTargetFps(string instanceId, int fps) => _targetFps[instanceId] = fps;
    public FramePacket? GetLatestFrame(string instanceId) => _latestFrames.TryGetValue(instanceId, out var f) ? f : null;
    public bool IsCapturing(string instanceId) => _captureSessions.ContainsKey(instanceId);
    public void PauseCapture(string instanceId) { /* TODO */ }
    public void ResumeCapture(string instanceId) { /* TODO */ }

    public void Dispose()
    {
        foreach (var id in _captureSessions.Keys) StopCaptureAsync(id).Wait();
    }
}
