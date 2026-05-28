namespace FileWatcher.Models;

public sealed class AppConfig
{
    public List<SyncTaskConfig> Tasks { get; set; } = [];
}
