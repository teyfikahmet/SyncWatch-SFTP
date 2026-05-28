namespace FileWatcher.Models;

public sealed class SyncTaskViewModel : ObservableObject
{
    private string _taskName = "New Task";
    private bool _runAtStartup;
    private string _localPath = string.Empty;
    private string _remotePath = string.Empty;
    private string _host = string.Empty;
    private string _port = "22";
    private string _username = string.Empty;
    private string? _password;
    private string? _privateKeyPath;
    private bool _usePasswordAuthentication;
    private string _ignoreListText = "*.dll";
    private string _statusText = "Stopped";
    private string _lastActivityText = "No activity yet";

    public string TaskName
    {
        get => _taskName;
        set => SetProperty(ref _taskName, value);
    }

    public bool RunAtStartup
    {
        get => _runAtStartup;
        set => SetProperty(ref _runAtStartup, value);
    }

    public string LocalPath
    {
        get => _localPath;
        set => SetProperty(ref _localPath, value);
    }

    public string RemotePath
    {
        get => _remotePath;
        set => SetProperty(ref _remotePath, value);
    }

    public string Host
    {
        get => _host;
        set => SetProperty(ref _host, value);
    }

    public string Port
    {
        get => _port;
        set => SetProperty(ref _port, value);
    }

    public string Username
    {
        get => _username;
        set => SetProperty(ref _username, value);
    }

    public string? Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public string? PrivateKeyPath
    {
        get => _privateKeyPath;
        set => SetProperty(ref _privateKeyPath, value);
    }

    public bool UsePasswordAuthentication
    {
        get => _usePasswordAuthentication;
        set => SetProperty(ref _usePasswordAuthentication, value);
    }

    public string IgnoreListText
    {
        get => _ignoreListText;
        set => SetProperty(ref _ignoreListText, value);
    }

    public string StatusText
    {
        get => _statusText;
        set
        {
            if (SetProperty(ref _statusText, value))
            {
                RaisePropertyChanged(nameof(IsWorking));
                RaisePropertyChanged(nameof(WorkingStateText));
            }
        }
    }

    public string LastActivityText
    {
        get => _lastActivityText;
        set => SetProperty(ref _lastActivityText, value);
    }

    public bool IsWorking => StatusText is "Watching" or "Processing change";

    public string WorkingStateText => IsWorking ? "Working" : "Not Working";

    public void SetStatus(string status)
    {
        StatusText = status;

        if (status is not "Watching")
        {
            LastActivityText = status;
        }
    }

    public SyncTaskConfig ToConfig()
    {
        var normalizedPassword = string.IsNullOrWhiteSpace(Password) ? null : Password;

        return new SyncTaskConfig
        {
            TaskName = TaskName,
            RunAtStartup = RunAtStartup,
            LocalPath = LocalPath,
            RemotePath = RemotePath,
            Host = Host,
            Port = int.TryParse(Port, out var port) ? port : 22,
            Username = Username,
            Password = normalizedPassword,
            PrivateKeyPath = string.IsNullOrWhiteSpace(PrivateKeyPath) ? null : PrivateKeyPath,
            IgnoreList = IgnoreListText
                .Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToList()
        };
    }

    public static SyncTaskViewModel FromConfig(SyncTaskConfig config)
    {
        return new SyncTaskViewModel
        {
            TaskName = config.TaskName,
            RunAtStartup = config.RunAtStartup,
            LocalPath = config.LocalPath,
            RemotePath = config.RemotePath,
            Host = config.Host,
            Port = config.Port.ToString(),
            Username = config.Username,
            Password = config.Password,
            PrivateKeyPath = config.PrivateKeyPath,
            UsePasswordAuthentication = !string.IsNullOrWhiteSpace(config.Password),
            IgnoreListText = string.Join(Environment.NewLine, config.IgnoreList),
            StatusText = "Ready",
            LastActivityText = "Ready"
        };
    }

    public static SyncTaskViewModel CreateNew() => new();
}
