namespace FileWatcher.Models;

public sealed class SyncTaskConfig
{
    public string TaskName { get; set; } = string.Empty;
    public bool RunAtStartup { get; set; }
    public string LocalPath { get; set; } = string.Empty;
    public string RemotePath { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 22;
    public string Username { get; set; } = string.Empty;
    public string? Password { get; set; }
    public string? PrivateKeyPath { get; set; }
    public List<string> IgnoreList { get; set; } = [];

    public void Normalize()
    {
        TaskName = TaskName.Trim();
        LocalPath = LocalPath.Trim();
        RemotePath = RemotePath.Trim();
        Host = Host.Trim();
        Username = Username.Trim();
        Password = string.IsNullOrWhiteSpace(Password) ? null : Password.Trim();
        PrivateKeyPath = string.IsNullOrWhiteSpace(PrivateKeyPath) ? null : PrivateKeyPath.Trim();
        IgnoreList = IgnoreList
            .Where(static item => !string.IsNullOrWhiteSpace(item))
            .Select(static item => item.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
