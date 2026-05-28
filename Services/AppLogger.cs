using FileWatcher.Models;

namespace FileWatcher.Services;

public sealed class AppLogger
{
    private readonly object _syncRoot = new();

    public event EventHandler<LogEntry>? EntryWritten;

    public void Info(string message) => Write(LogLevel.Info, message);

    public void Success(string message) => Write(LogLevel.Success, message);

    public void Warning(string message) => Write(LogLevel.Warning, message);

    public void Error(string message) => Write(LogLevel.Error, message);

    public void Write(LogLevel level, string message)
    {
        lock (_syncRoot)
        {
            EntryWritten?.Invoke(this, new LogEntry(level, message));
        }
    }
}
