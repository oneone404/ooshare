namespace HostPC.Core.Models;

public class HostCommand
{
    public string CommandId { get; set; } = Guid.NewGuid().ToString();
    public string Type { get; set; } = "";
    public string InstanceId { get; set; } = "";
    public Dictionary<string, object> Parameters { get; set; } = new();
}

public class CommandResult
{
    public string CommandId { get; set; } = "";
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public object? Data { get; set; }
}
