using System.Collections.Concurrent;
using System.Diagnostics;
using HostPC.Core.Interfaces;
using HostPC.Core.Logging;
using HostPC.Core.Models;

namespace HostPC.Input.Services;

public class AdbInputEngine : IInputEngine, IDisposable
{
    private readonly HostLogger _logger = HostLogger.Instance;
    private readonly IInstanceRegistry _registry;
    private readonly string _adbPath;
    
    // Luu session dang cho (InstanceId -> Process)
    private readonly ConcurrentDictionary<string, Process> _adbSessions = new();

    public AdbInputEngine(IInstanceRegistry registry, string adbPath)
    {
        _registry = registry;
        _adbPath = adbPath;
    }

    public async Task<bool> TapAsync(string instanceId, int x, int y, CancellationToken ct = default)
    {
        return await SendCommandAsync(instanceId, $"input tap {x} {y}");
    }

    public async Task<bool> SwipeAsync(string instanceId, int x1, int y1, int x2, int y2, int durationMs = 300, CancellationToken ct = default)
    {
        return await SendCommandAsync(instanceId, $"input swipe {x1} {y1} {x2} {y2} {durationMs}");
    }

    public Task<bool> MouseDownAsync(string instanceId, int x, int y, CancellationToken ct = default) => Task.FromResult(false);
    public Task<bool> MouseMoveAsync(string instanceId, int x, int y, CancellationToken ct = default) => Task.FromResult(false);
    public Task<bool> MouseUpAsync(string instanceId, int x, int y, CancellationToken ct = default) => Task.FromResult(false);

    public async Task<bool> KeyEventAsync(string instanceId, int keyCode, CancellationToken ct = default)
    {
        return await SendCommandAsync(instanceId, $"input keyevent {keyCode}");
    }

    public async Task<bool> TextInputAsync(string instanceId, string text, CancellationToken ct = default)
    {
        // ADB yeu cau thay the dau cach bang %s
        string escapedText = text.Replace(" ", "%s");
        return await SendCommandAsync(instanceId, $"input text {escapedText}");
    }
    
    // Xoa cai cu khong dung

    public async Task<bool> BackAsync(string instanceId, CancellationToken ct = default)
    {
        return await KeyEventAsync(instanceId, 4, ct); // 4 is KEYCODE_BACK
    }

    public async Task<bool> HomeAsync(string instanceId, CancellationToken ct = default)
    {
        return await KeyEventAsync(instanceId, 3, ct); // 3 is KEYCODE_HOME
    }

    public Task<bool> IsConnectedAsync(string instanceId, CancellationToken ct = default)
    {
        if (!_adbSessions.TryGetValue(instanceId, out var proc)) return Task.FromResult(false);
        return Task.FromResult(!proc.HasExited);
    }

    public Task<bool> OpenSessionAsync(string instanceId, CancellationToken ct = default)
    {
        if (_adbSessions.ContainsKey(instanceId)) return Task.FromResult(true);

        var instance = _registry.GetById(instanceId);
        if (instance == null || string.IsNullOrEmpty(instance.AdbSerial))
        {
            _logger.Warning("Input", $"Khong tim thay instance hoac ADB serial cho {instanceId}");
            return Task.FromResult(false);
        }

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = _adbPath,
                Arguments = $"-s {instance.AdbSerial} shell",
                RedirectStandardInput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            var process = Process.Start(psi);
            if (process == null) return Task.FromResult(false);

            _adbSessions[instanceId] = process;
            _logger.Info("Input", $"Da mo persistent session cho {instanceId} ({instance.AdbSerial})");
            return Task.FromResult(true);
        }
        catch (Exception ex)
        {
            _logger.Error("Input", $"Xay ra loi khi mo session cho {instanceId}: {ex.Message}");
            return Task.FromResult(false);
        }
    }

    private async Task<bool> SendCommandAsync(string instanceId, string command)
    {
        if (!_adbSessions.TryGetValue(instanceId, out var proc) || proc.HasExited)
        {
            if (!await OpenSessionAsync(instanceId)) return false;
            proc = _adbSessions[instanceId];
        }

        try
        {
            await proc.StandardInput.WriteLineAsync(command);
            await proc.StandardInput.FlushAsync();
            return true;
        }
        catch (Exception ex)
        {
            _logger.Error("Input", $"Loi khi gui lenh den {instanceId}: {ex.Message}");
            _adbSessions.TryRemove(instanceId, out _);
            return false;
        }
    }

    public Task CloseSessionAsync(string instanceId)
    {
        if (_adbSessions.TryRemove(instanceId, out var proc))
        {
            try { proc.Kill(); } catch { }
        }
        return Task.CompletedTask;
    }

    public Task CloseAllSessionsAsync()
    {
        foreach (var id in _adbSessions.Keys)
        {
            CloseSessionAsync(id);
        }
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        CloseAllSessionsAsync().Wait();
    }
}
