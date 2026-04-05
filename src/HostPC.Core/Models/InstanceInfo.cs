using System.Text.Json.Serialization;

namespace HostPC.Core.Models;

public class InstanceInfo
{
    public string InstanceId { get; set; } = "";
    public string DisplayName { get; set; } = "";
    
    // Khong nen Hwnd ra JSON vi no la Pointer gay loi
    [JsonIgnore]
    public nint Hwnd { get; set; }
    
    // Dung cai nay de gui ra Web
    public long HwndLong => (long)Hwnd;

    public uint Pid { get; set; }
    public int LdIndex { get; set; }
    
    public WindowBounds Bounds { get; set; } = new();
    
    public bool IsOnline { get; set; }
    public bool IsVisible { get; set; }
    
    public int AdbPort { get; set; }
    public string AdbSerial { get; set; } = "";
    
    public int AdbWidth { get; set; }
    public int AdbHeight { get; set; }
    
    public DateTime LastSeen { get; set; }
}

public class WindowBounds
{
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
}
