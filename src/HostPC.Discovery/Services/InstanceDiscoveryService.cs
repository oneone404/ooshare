using System.Diagnostics;
using System.Text.RegularExpressions;
using HostPC.Core.Interfaces;
using HostPC.Core.Logging;
using HostPC.Core.Models;
using HostPC.Discovery.Helpers;

namespace HostPC.Discovery.Services;

public class InstanceDiscoveryService : IInstanceDiscovery
{
    private readonly HostLogger _logger = HostLogger.Instance;
    private readonly string _adbPath;

    public event EventHandler<List<InstanceInfo>>? InstancesChanged;

    public InstanceDiscoveryService(string adbPath)
    {
        _adbPath = adbPath;
    }

    public async Task<List<InstanceInfo>> ScanInstancesAsync(CancellationToken ct = default)
    {
        _logger.Info("Discovery", "Bắt đầu quét dàn LDPlayer...");

        var adbDevices = await ScanAdbDevicesAsync(ct);
        var instances = new List<InstanceInfo>();
        var processes = Process.GetProcessesByName("dnplayer");
        
        foreach (var proc in processes)
        {
            try
            {
                InstanceInfo? foundInfo = null;

                WinApi.EnumWindows((hWnd, lParam) =>
                {
                    WinApi.GetWindowThreadProcessId(hWnd, out uint windowPid);
                    if (windowPid == proc.Id && WinApi.IsWindowVisible(hWnd))
                    {
                        string className = WinApi.GetWindowClassName(hWnd);
                        string title = WinApi.GetWindowTitle(hWnd);

                        if (className.Contains("LDPlayerMainFrame") || className.Contains("RenderWindow"))
                        {
                            var (ldIndex, displayName) = ParseLdTitle(title);
                            WinApi.RECT rect;
                            WinApi.GetWindowRect(hWnd, out rect);

                            foundInfo = new InstanceInfo
                            {
                                InstanceId = $"ld_{ldIndex}_{proc.Id}",
                                DisplayName = title,
                                Hwnd = hWnd,
                                Pid = (uint)proc.Id,
                                LdIndex = ldIndex,
                                Bounds = new WindowBounds
                                {
                                    X = rect.Left, Y = rect.Top,
                                    Width = rect.Right - rect.Left, Height = rect.Bottom - rect.Top
                                },
                                IsOnline = true,
                                AdbPort = 5554 + (ldIndex * 2),
                                LastSeen = DateTime.UtcNow
                            };

                            foundInfo.AdbSerial = adbDevices.FirstOrDefault(d => d.EndsWith(foundInfo.AdbPort.ToString()) || d.EndsWith((foundInfo.AdbPort + 1).ToString())) 
                                ?? $"127.0.0.1:{foundInfo.AdbPort + 1}";
                            return false; 
                        }
                    }
                    return true;
                }, nint.Zero);

                if (foundInfo != null && !instances.Any(i => i.Pid == foundInfo.Pid))
                {
                    instances.Add(foundInfo);
                }
            }
            catch { }
        }

        // Lay thong tin Adb Size tung cai mot (On dinh hon)
        foreach (var inst in instances)
        {
            if (!string.IsNullOrEmpty(inst.AdbSerial))
            {
                try
                {
                    var sizeStr = await GetAdbResultAsync($"-s {inst.AdbSerial} shell wm size", ct);
                    var sizeMatch = Regex.Match(sizeStr, @"(\d+)x(\d+)");
                    if (sizeMatch.Success)
                    {
                        inst.AdbWidth = int.Parse(sizeMatch.Groups[1].Value);
                        inst.AdbHeight = int.Parse(sizeMatch.Groups[2].Value);
                    }
                }
                catch { }
            }
        }

        _logger.Info("Discovery", $"Đã quét xong. Tìm thấy {instances.Count} máy.");
        InstancesChanged?.Invoke(this, instances);
        return instances;
    }

    private async Task<string> GetAdbResultAsync(string arguments, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = _adbPath,
            Arguments = arguments,
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var proc = Process.Start(psi);
        if (proc == null) return "";
        return await proc.StandardOutput.ReadToEndAsync(ct);
    }

    private async Task<List<string>> ScanAdbDevicesAsync(CancellationToken ct)
    {
        var devices = new List<string>();
        try
        {
            var result = await GetAdbResultAsync("devices", ct);
            var lines = result.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var line in lines.Skip(1))
            {
                var parts = line.Split('\t');
                if (parts.Length > 0) devices.Add(parts[0].Trim());
            }
        }
        catch { }
        return devices;
    }

    private (int index, string displayName) ParseLdTitle(string title)
    {
        var match = Regex.Match(title, @"LDPlayer\(?(\d+)\)?");
        if (match.Success) return (int.Parse(match.Groups[1].Value), title);
        match = Regex.Match(title, @"LD-(\d+)");
        if (match.Success) return (int.Parse(match.Groups[1].Value), title);
        return (0, title);
    }

    public Task StartAutoRefreshAsync(int intervalMs, CancellationToken ct = default) => Task.CompletedTask;
    public void StopAutoRefresh() {}
}
