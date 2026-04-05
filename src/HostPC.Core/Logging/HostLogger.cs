using System.Collections.Concurrent;

namespace HostPC.Core.Logging;

public enum LogLevel
{
    Debug,
    Info,
    Warning,
    Error
}

/// <summary>
/// Entry log.
/// </summary>
public class LogEntry
{
    public DateTime Timestamp { get; init; } = DateTime.Now;
    public LogLevel Level { get; init; }
    public string Source { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
}

/// <summary>
/// Logger don gian cho Host PC.
/// Thread-safe, luu log vao buffer va file.
/// </summary>
public class HostLogger
{
    private static readonly Lazy<HostLogger> _instance = new(() => new HostLogger());
    public static HostLogger Instance => _instance.Value;

    private readonly ConcurrentQueue<LogEntry> _buffer = new();
    private readonly string _logDir;
    private readonly string _logFile;
    private const int MaxBufferSize = 1000;

    /// <summary>
    /// Event khi co log moi (de UI subscribe).
    /// </summary>
    public event EventHandler<LogEntry>? LogAdded;

    /// <summary>
    /// Muc log toi thieu de ghi.
    /// </summary>
    public LogLevel MinLevel { get; set; } = LogLevel.Info;

    private HostLogger()
    {
        _logDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "HostPC", "logs");
        Directory.CreateDirectory(_logDir);
        _logFile = Path.Combine(_logDir, $"host_{DateTime.Now:yyyyMMdd}.log");
    }

    public void Debug(string source, string message) => Log(LogLevel.Debug, source, message);
    public void Info(string source, string message) => Log(LogLevel.Info, source, message);
    public void Warning(string source, string message) => Log(LogLevel.Warning, source, message);
    public void Error(string source, string message) => Log(LogLevel.Error, source, message);

    private void Log(LogLevel level, string source, string message)
    {
        if (level < MinLevel) return;

        var entry = new LogEntry
        {
            Level = level,
            Source = source,
            Message = message
        };

        // Giu buffer khong qua lon
        while (_buffer.Count >= MaxBufferSize)
        {
            _buffer.TryDequeue(out _);
        }
        _buffer.Enqueue(entry);

        // Ghi ra file (append)
        try
        {
            var line = $"[{entry.Timestamp:HH:mm:ss.fff}] [{level,-7}] [{source}] {message}";
            File.AppendAllText(_logFile, line + Environment.NewLine);
            Console.WriteLine(line); // Đẩy log ra Terminal màu đen để User dễ debug!
        }
        catch
        {
            // Silent fail khi ghi file
        }

        // Notify UI
        LogAdded?.Invoke(this, entry);
    }

    /// <summary>
    /// Lay tat ca log trong buffer.
    /// </summary>
    public IReadOnlyCollection<LogEntry> GetRecentLogs()
    {
        return _buffer.ToArray();
    }

    /// <summary>
    /// Xoa buffer.
    /// </summary>
    public void ClearBuffer()
    {
        while (_buffer.TryDequeue(out _)) { }
    }
}
