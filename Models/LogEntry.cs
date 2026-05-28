namespace FileWatcher.Models;

public sealed class LogEntry
{
    public LogEntry(LogLevel level, string message)
    {
        Level = level;
        var timestamp = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss");
        Message = $"[{timestamp}] {message}";
    }

    public LogLevel Level { get; }

    public string Message { get; }
}
