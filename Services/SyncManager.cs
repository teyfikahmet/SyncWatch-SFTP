using FileWatcher.Models;

namespace FileWatcher.Services;

public sealed class SyncManager
{
    private readonly AppLogger _logger;
    private readonly ConfigManager _configManager;
    private readonly List<TaskWorker> _workers = [];

    public SyncManager(AppLogger logger)
    {
        _logger = logger;
        _configManager = new ConfigManager(logger);
    }

    public IReadOnlyList<SyncTaskConfig> Tasks { get; private set; } = [];

    public string ConfigPath => _configManager.ConfigPath;

    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        var config = await _configManager.LoadAsync(cancellationToken);
        Tasks = config.Tasks;
    }

    public async Task SaveAsync(IEnumerable<SyncTaskViewModel> tasks, CancellationToken cancellationToken)
    {
        var config = new AppConfig
        {
            Tasks = tasks.Select(task => task.ToConfig()).ToList()
        };

        await _configManager.SaveAsync(config, cancellationToken);
        Tasks = config.Tasks;
    }

    public async Task StartAsync(IEnumerable<SyncTaskViewModel> tasks, CancellationToken cancellationToken)
        => await StartAsync(tasks, startOnlyStartupTasks: false, cancellationToken);

    public async Task StartStartupTasksAsync(IEnumerable<SyncTaskViewModel> tasks, CancellationToken cancellationToken)
        => await StartAsync(tasks, startOnlyStartupTasks: true, cancellationToken);

    private async Task StartAsync(IEnumerable<SyncTaskViewModel> tasks, bool startOnlyStartupTasks, CancellationToken cancellationToken)
    {
        await StopAsync();

        foreach (var taskViewModel in tasks)
        {
            if (startOnlyStartupTasks && !taskViewModel.RunAtStartup)
            {
                taskViewModel.SetStatus("Manual");
                continue;
            }

            var config = taskViewModel.ToConfig();
            try
            {
                var worker = new TaskWorker(config, _logger);
                worker.StatusChanged += (_, status) => taskViewModel.SetStatus(status);
                await worker.StartAsync(cancellationToken);
                _workers.Add(worker);
                taskViewModel.SetStatus("Watching");
            }
            catch (Exception exception)
            {
                taskViewModel.SetStatus("Error");
                _logger.Error($"[{config.TaskName}] Failed to start: {exception.Message}");
            }
        }

        if (_workers.Count > 0)
        {
            _logger.Success(startOnlyStartupTasks ? "Startup tasks are running." : "Monitoring started.");
        }
        else
        {
            _logger.Warning(startOnlyStartupTasks
                ? "No tasks are marked to run at startup."
                : "No tasks were started. Check the configuration values.");
        }
    }

    public async Task StopAsync()
    {
        foreach (var worker in _workers)
        {
            await worker.DisposeAsync();
        }

        _workers.Clear();
    }

    public async Task<string> TestConnectionAsync(SyncTaskConfig config, CancellationToken cancellationToken)
    {
        using var uploader = new SftpUploader(config, _logger);
        await uploader.TestConnectionAsync(cancellationToken);
        return $"[{config.TaskName}] Authentication to {config.Host}:{config.Port} succeeded.";
    }
}
