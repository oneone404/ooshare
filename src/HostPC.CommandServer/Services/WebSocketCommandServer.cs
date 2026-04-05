using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Collections.Concurrent;
using HostPC.Core.Interfaces;
using HostPC.Core.Logging;
using HostPC.Core.Models;

namespace HostPC.CommandServer.Services;

public class WebSocketCommandServer : ICommandServer, IDisposable
{
    private readonly HostLogger _logger = HostLogger.Instance;
    private readonly IInputEngine _input;
    private readonly IInstanceRegistry _registry;
    private readonly ICaptureEngine _capture;
    private readonly IInstanceDiscovery _discovery;
    private readonly ICoordinateMapper _mapper;
    private ClientWebSocket? _wsClient;
    private bool _isRunning;
    private int _connectedClients = 0;
    private CancellationTokenSource? _connectionCts;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private string? _currentSelectedId;

    public bool IsRunning => _isRunning;
    public int ConnectedClients => _connectedClients;

    public WebSocketCommandServer(IInputEngine input, IInstanceRegistry registry, ICaptureEngine capture, IInstanceDiscovery discovery, ICoordinateMapper mapper)
    {
        _input = input;
        _registry = registry;
        _capture = capture;
        _discovery = discovery;
        _mapper = mapper;
    }

    public Task StartAsync(int port, CancellationToken ct = default)
    {
        if (_isRunning) return Task.CompletedTask;
        _logger.Info("Relay", $"SaaS Cloud Link sequence stand-by...");
        
        // Gỡ bỏ việc tự động chạy ConnectOutboundLoop để tránh xung đột với UI
        return Task.CompletedTask;
    }

    public async Task ManualConnectAsync()
    {
        if (_isRunning) return;
        _connectionCts = new CancellationTokenSource();
        _ = Task.Run(() => ConnectOutboundLoop(_connectionCts.Token));
    }

    private async Task ConnectOutboundLoop(CancellationToken ct)
    {
        string apiUrl = "http://localhost:4000/api/auth/login";
        string saasUrl = "ws://localhost:4000/"; 

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var config = HostPC.Core.Configuration.ConfigManager.Load();
                string user = config.SaaSUsername;
                string pass = config.SaaSPassword;
                string token = "";

                if (string.IsNullOrEmpty(user) || string.IsNullOrEmpty(pass)) {
                    _logger.Error("Relay", "Chưa điền Tài khoản/Mật khẩu vào phần Settings! Đang kết nối dưới dạng Khách Vãng Lai...");
                } else {
                    _logger.Info("Relay", $"Đang thỉnh cầu Thẻ bài (Token) từ Trạm Mây cho thủ lĩnh [{user}]...");
                    using var http = new HttpClient();
                    var payload = new { username = user, password = pass };
                    var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    
                    var res = await http.PostAsync(apiUrl, content, ct);
                    if (!res.IsSuccessStatusCode) {
                        _logger.Error("Relay", $"Đăng nhập SaaS thất bại: {await res.Content.ReadAsStringAsync(ct)}");
                        await Task.Delay(5000, ct);
                        continue;
                    }
                    
                    var jsonStr = await res.Content.ReadAsStringAsync(ct);
                    var dict = JsonSerializer.Deserialize<Dictionary<string, object>>(jsonStr);
                    if (dict != null && dict.TryGetValue("token", out var t) && t is JsonElement el) {
                        token = el.GetString() ?? "";
                    }
                    _logger.Info("Relay", "🔑 Ám hiệu thành công. Đã thu nạp Thẻ Token!");
                }

                _wsClient = new ClientWebSocket();
                _wsClient.Options.SetRequestHeader("Role", "HostPC");
                if (!string.IsNullOrEmpty(token)) {
                    // Dán thẻ Token vào cuống vé WebSocket !!! CựC KỲ BẢO MẬT
                    _wsClient.Options.SetRequestHeader("Authorization", "Bearer " + token);
                }

                _logger.Info("Relay", $"Bắn tín hiệu kết nối WebSocket lên Cloud: {saasUrl}");
                await _wsClient.ConnectAsync(new Uri(saasUrl), ct);
                
                _isRunning = true;
                _connectedClients = 1; // Đại diện cho trạng thái đường truyền đã nối
                _logger.Info("Relay", "✅ Đã luồn thành công vào Tổng Đài Node.js SaaS!");

                var buffer = new byte[1024 * 64];

                while (_wsClient.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    var result = await _wsClient.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                    if (result.MessageType == WebSocketMessageType.Close) break;

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        string message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                        _ = ProcessCommandAsync(_wsClient, message, ct);
                    }
                }
            }
            catch (Exception ex)
            {
                System.IO.File.AppendAllText("emergency_crash.txt", DateTime.Now.ToString() + ": " + ex.ToString() + Environment.NewLine);
                _logger.Error("Relay", $"Mất kết nối với Đám mây: {ex.Message}. Đang thử gọi lại...");
            }
            finally
            {
                _isRunning = false;
                _connectedClients = 0;
                if (_wsClient != null) {
                    try { _wsClient.Dispose(); } catch { }
                }
            }

            // Chờ 3 giây trước khu thử quay số lại
            await Task.Delay(3000, ct);
        }
    }

    public async Task SingleScanAndReportAsync()
    {
        try 
        {
            _logger.Info("Server", "Single Scan & Report Triggered...");
            var list = await _discovery.ScanInstancesAsync();
            _registry.Update(list);
            
            var devicesPayload = new System.Collections.Generic.List<object>();

            // TỰ ĐỘNG BẬT CAPTURE VÀ CHUẨN BỊ PAYLOAD
            foreach (var inst in list) {
                if (!_capture.IsCapturing(inst.InstanceId)) {
                     _capture.StartCaptureAsync(inst.InstanceId);
                     _capture.SetTargetFps(inst.InstanceId, 5); // Tốc độ preview tiết kiệm
                }
            }

            // Gửi host_info lên SaaS
            if (_wsClient != null && _wsClient.State == WebSocketState.Open) {
                var config = HostPC.Core.Configuration.ConfigManager.Load();
                var hostName = "PC-" + config.SaaSUsername;
                var msg = new {
                    type = "host_info",
                    hostPcName = hostName,
                    devices = list.Select(x => new { ldIndex = x.LdIndex })
                };
                await SendTextAsync(_wsClient, JsonSerializer.Serialize(msg));
                
                // Gửi thêm gói instances (cho dashboard trực tiếp nếu gọi scan)
                var rawMsg = new { Type = "instances", Data = list };
                await SendTextAsync(_wsClient, JsonSerializer.Serialize(rawMsg));
                
                _logger.Info("Server", $"Đã quét 1 lần và báo cáo {list.Count} LDPlayer lên Mây.");
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Server", $"Lỗi quét LD: {ex.Message}");
        }
    }

    private async Task ProcessCommandAsync(WebSocket socket, string json, CancellationToken ct)
    {
        try
        {
            var command = JsonSerializer.Deserialize<HostCommand>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (command == null) return;

            string instanceId = command.InstanceId ?? "";
            bool success = false;

            if (command.Type.ToLower() == "scan")
            {
                await SingleScanAndReportAsync();
                return;
            }

            if (command.Type.ToLower() == "get_instances")
            {
                var insts = _registry.GetAll();
                await SendTextAsync(socket, JsonSerializer.Serialize(new { Type = "instances", Data = insts }));
                return;
            }

            if (command.Type.ToLower() == "sync_fps")
            {
                if (command.Parameters.ContainsKey("fpsMap") && command.Parameters["fpsMap"] is JsonElement fpsMapEl) {
                    _logger.Info("Server", "Đang áp dụng bảng FPS mới từ Cloud...");

                    var allInstances = _registry.GetAll();
                    var config = HostPC.Core.Configuration.ConfigManager.Load();
                    var hostName = "PC-" + config.SaaSUsername;

                    foreach (var inst in allInstances) {
                        string globalId = $"{hostName}_{inst.LdIndex}";
                        int targetFps = 0;

                        // Tìm trong Map do Server gửi xuống (Hỗ trợ case-insensitive bằng cách loop nếu cần, nhưng thường match chuẩn)
                        bool found = false;
                        foreach (var prop in fpsMapEl.EnumerateObject()) {
                            if (string.Equals(prop.Name, globalId, StringComparison.OrdinalIgnoreCase)) {
                                targetFps = prop.Value.GetInt32();
                                found = true;
                                break;
                            }
                        }

                        if (found && targetFps > 0) {
                            await _capture.StartCaptureAsync(inst.InstanceId);
                            _capture.SetTargetFps(inst.InstanceId, targetFps);
                        } else {
                            // Nếu không tìm thấy hoặc FPS = 0 thì ngắt Capture
                            await _capture.StopCaptureAsync(inst.InstanceId);
                        }
                    }
                }
                return;
            }

            if (command.Type.ToLower() == "select")
            {
                // Giữ lại log để debug, nhưng logic chính đã nằm ở sync_fps
                return;
            }

            switch (command.Type.ToLower())
            {
                case "tap":
                    int clickX = GetInt(command.Parameters, "x");
                    int clickY = GetInt(command.Parameters, "y");
                    int sw = GetInt(command.Parameters, "sw"); // Source Width cua image tren Web
                    int sh = GetInt(command.Parameters, "sh"); // Source Height cua image tren Web
                    
                    var inst = _registry.GetById(instanceId);
                    if (_input is HostPC.Input.Services.Win32InputEngine)
                    {
                        // Win32 xai toa do anh (canvas) truc tiep (ban chat khong can scale)
                        success = await _input.TapAsync(instanceId, clickX, clickY);
                    }
                    else if (inst != null && sw > 0 && sh > 0)
                    {
                        var (adbX, adbY) = _mapper.Map(clickX, clickY, sw, sh, inst.AdbWidth, inst.AdbHeight);
                        success = await _input.TapAsync(instanceId, adbX, adbY);
                    }
                    else
                    {
                      success = await _input.TapAsync(instanceId, clickX, clickY);
                    }
                    break;
                case "swipe":
                    int sx = GetInt(command.Parameters, "sx");
                    int sy = GetInt(command.Parameters, "sy");
                    int ex = GetInt(command.Parameters, "ex");
                    int ey = GetInt(command.Parameters, "ey");
                    int sw_w = GetInt(command.Parameters, "sw");
                    int sh_w = GetInt(command.Parameters, "sh");
                    int dur = GetInt(command.Parameters, "dur");
                    
                    var instSwipe = _registry.GetById(instanceId);
                    if (_input is HostPC.Input.Services.Win32InputEngine)
                    {
                        success = await _input.SwipeAsync(instanceId, sx, sy, ex, ey, dur > 0 ? dur : 300);
                    }
                    else if (instSwipe != null && sw_w > 0 && sh_w > 0)
                    {
                        var (adbSx, adbSy) = _mapper.Map(sx, sy, sw_w, sh_w, instSwipe.AdbWidth, instSwipe.AdbHeight);
                        var (adbEx, adbEy) = _mapper.Map(ex, ey, sw_w, sh_w, instSwipe.AdbWidth, instSwipe.AdbHeight);
                        success = await _input.SwipeAsync(instanceId, adbSx, adbSy, adbEx, adbEy, dur > 0 ? dur : 300);
                    }
                    else
                    {
                        success = await _input.SwipeAsync(instanceId, sx, sy, ex, ey, dur > 0 ? dur : 300);
                    }
                    break;
                case "mousedown":
                    success = await _input.MouseDownAsync(instanceId, GetInt(command.Parameters, "x"), GetInt(command.Parameters, "y"));
                    break;
                case "mousemove":
                    success = await _input.MouseMoveAsync(instanceId, GetInt(command.Parameters, "x"), GetInt(command.Parameters, "y"));
                    break;
                case "mouseup":
                    success = await _input.MouseUpAsync(instanceId, GetInt(command.Parameters, "x"), GetInt(command.Parameters, "y"));
                    break;
                case "text":
                    string text = command.Parameters.TryGetValue("text", out var t) ? t.ToString() ?? "" : "";
                    success = await _input.TextInputAsync(instanceId, text);
                    break;
                case "keyevent":
                    int keycode = GetInt(command.Parameters, "keycode");
                    success = await _input.KeyEventAsync(instanceId, keycode);
                    break;
                case "backspace": success = await _input.KeyEventAsync(instanceId, 67); break;
                case "enter": success = await _input.KeyEventAsync(instanceId, 66); break;
                case "ctrl_a": success = await _input.KeyEventAsync(instanceId, 1001); break; // To hop Ctrl+A
                case "ctrl_c": success = await _input.KeyEventAsync(instanceId, 1002); break; // To hop Ctrl+C
                case "back": success = await _input.BackAsync(instanceId); break;
                case "home": success = await _input.HomeAsync(instanceId); break;
            }

            await SendTextAsync(socket, JsonSerializer.Serialize(new CommandResult { CommandId = command.CommandId, Success = success }));
        }
        catch { }
    }

    public void PushFrame(FramePacket frame)
    {
        if (_wsClient == null || _wsClient.State != WebSocketState.Open) return;

        try
        {
            using var ms = new MemoryStream();
            
            // Xây dựng Mã định danh dùng chung (Global ID) để Dashboard Web có thể nhận diện được
            var inst = _registry.GetById(frame.InstanceId);
            var config = HostPC.Core.Configuration.ConfigManager.Load();
            var hostName = "PC-" + config.SaaSUsername;
            string globalId = inst != null ? $"{hostName}_{inst.LdIndex}" : frame.InstanceId;

            // Ghi ID thiết bị vào đầu gói tin (Max 32 chars)
            byte[] idBytes = Encoding.UTF8.GetBytes(globalId.PadRight(32));
            ms.Write(idBytes, 0, 32);

            GCHandle handle = GCHandle.Alloc(frame.PixelData, GCHandleType.Pinned);
            try
            {
                using var bmp = new Bitmap(frame.Width, frame.Height, frame.Stride, PixelFormat.Format32bppArgb, handle.AddrOfPinnedObject());
                bmp.Save(ms, ImageFormat.Jpeg);
            }
            finally { handle.Free(); }
            
            _ = BroadcastAsync(ms.ToArray(), WebSocketMessageType.Binary);
        }
        catch { }
    }

    private async Task BroadcastAsync(byte[] data, WebSocketMessageType type)
    {
        if (_wsClient == null || _wsClient.State != WebSocketState.Open) return;

        if (type == WebSocketMessageType.Binary)
        {
            // Bỏ khung hình nếu Mạng Node.js đang nghẽn chưa kịp nhận
            if (!_sendLock.Wait(0)) return; 
        }
        else
        {
            await _sendLock.WaitAsync(CancellationToken.None);
        }

        try 
        { 
            await _wsClient.SendAsync(new ArraySegment<byte>(data), type, true, CancellationToken.None); 
        }
        catch { }
        finally
        {
            _sendLock.Release();
        }
    }

    private async Task SendTextAsync(WebSocket socket, string text)
    {
        if (socket == null || socket.State != WebSocketState.Open) return;
        var bytes = Encoding.UTF8.GetBytes(text);
        
        await _sendLock.WaitAsync(CancellationToken.None);
        try 
        {
            await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch { }
        finally
        {
            _sendLock.Release();
        }
    }

    private int GetInt(Dictionary<string, object> dict, string key)
    {
        if (dict != null && dict.TryGetValue(key, out var val) && val is JsonElement el) return el.GetInt32();
        return 0;
    }

    public void StopAsync() => Dispose();
    public void BroadcastUpdate(string message) { }
    public void Dispose() { 
        _isRunning = false; 
        _connectedClients = 0;
        _connectionCts?.Cancel();
        _connectionCts?.Dispose();
        _connectionCts = null;
        if (_wsClient != null) { try { _wsClient.Dispose(); } catch { } } 
    }
    Task ICommandServer.StopAsync() { StopAsync(); return Task.CompletedTask; }
}
