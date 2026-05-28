using System.Collections.ObjectModel;
using System.ComponentModel;

namespace FileWatcher.Models;

public sealed class MainViewModel : ObservableObject
{
    private SyncTaskViewModel? _selectedTask;
    private string _configPath = string.Empty;

    public ObservableCollection<SyncTaskViewModel> Tasks { get; } = [];

    public ObservableCollection<LogEntry> Logs { get; } = [];

    public SyncTaskViewModel? SelectedTask
    {
        get => _selectedTask;
        set
        {
            if (SetProperty(ref _selectedTask, value))
            {
                RaisePropertyChanged(nameof(HasSelectedTask));
            }
        }
    }

    public string ConfigPath
    {
        get => _configPath;
        set => SetProperty(ref _configPath, value);
    }

    public bool HasSelectedTask => SelectedTask is not null;

    public int StartupTaskCount => Tasks.Count(task => task.RunAtStartup);

    public int WorkingTaskCount => Tasks.Count(task => task.IsWorking);

    public void LoadTasks(IEnumerable<SyncTaskConfig> tasks)
    {
        Tasks.Clear();
        foreach (var task in tasks.Select(SyncTaskViewModel.FromConfig))
        {
            task.PropertyChanged += OnTaskPropertyChanged;
            Tasks.Add(task);
        }

        if (Tasks.Count == 0)
        {
            var draftTask = SyncTaskViewModel.CreateNew();
            RegisterTask(draftTask);
            Tasks.Add(draftTask);
        }

        SelectedTask = Tasks.FirstOrDefault();
        RaisePropertyChanged(nameof(StartupTaskCount));
        RaisePropertyChanged(nameof(WorkingTaskCount));
    }

    public void AddLog(LogEntry entry)
    {
        Logs.Add(entry);
        while (Logs.Count > 500)
        {
            Logs.RemoveAt(0);
        }
    }

    public void RefreshSummary()
    {
        RaisePropertyChanged(nameof(StartupTaskCount));
        RaisePropertyChanged(nameof(WorkingTaskCount));
    }

    public IReadOnlyList<SyncTaskViewModel> GetTrackedTasksSnapshot()
    {
        if (SelectedTask is not null && !Tasks.Contains(SelectedTask))
        {
            RegisterTask(SelectedTask);
            Tasks.Add(SelectedTask);
        }

        RaisePropertyChanged(nameof(StartupTaskCount));
        return Tasks.ToList();
    }

    public void RegisterTask(SyncTaskViewModel task)
    {
        task.PropertyChanged += OnTaskPropertyChanged;
        RaisePropertyChanged(nameof(StartupTaskCount));
        RaisePropertyChanged(nameof(WorkingTaskCount));
    }

    public void UnregisterTask(SyncTaskViewModel task)
    {
        task.PropertyChanged -= OnTaskPropertyChanged;
        RaisePropertyChanged(nameof(StartupTaskCount));
        RaisePropertyChanged(nameof(WorkingTaskCount));
    }

    private void OnTaskPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SyncTaskViewModel.RunAtStartup))
        {
            RaisePropertyChanged(nameof(StartupTaskCount));
        }

        if (e.PropertyName is nameof(SyncTaskViewModel.StatusText) or nameof(SyncTaskViewModel.IsWorking))
        {
            RaisePropertyChanged(nameof(WorkingTaskCount));
        }
    }
}
