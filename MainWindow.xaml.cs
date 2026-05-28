using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using FileWatcher.Models;
using FileWatcher.Services;

namespace FileWatcher;

public partial class MainWindow : Window
{
    private readonly AppLogger _logger;
    private readonly MainViewModel _viewModel;
    private readonly SyncManager _syncManager;

    public MainWindow()
    {
        InitializeComponent();

        _logger = new AppLogger();
        _syncManager = new SyncManager(_logger);
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        _logger.EntryWritten += OnLogEntryWritten;

        Loaded += MainWindow_OnLoaded;
        Closing += MainWindow_OnClosing;
    }

    private async void MainWindow_OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _syncManager.InitializeAsync(CancellationToken.None);
            _viewModel.LoadTasks(_syncManager.Tasks);
            _viewModel.ConfigPath = _syncManager.ConfigPath;
            _viewModel.AddLog(new LogEntry(LogLevel.Info, $"Loaded {_viewModel.Tasks.Count} task(s) from '{_viewModel.ConfigPath}'."));
            await _syncManager.StartStartupTasksAsync(_viewModel.Tasks, CancellationToken.None);
            ServerPasswordBox.Password = _viewModel.SelectedTask?.Password ?? string.Empty;
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void MainWindow_OnClosing(object? sender, CancelEventArgs e)
    {
        Closing -= MainWindow_OnClosing;
        await _syncManager.StopAsync();
    }

    private void OnLogEntryWritten(object? sender, LogEntry entry)
    {
        Dispatcher.Invoke(() =>
        {
            _viewModel.AddLog(entry);

            if (_viewModel.Logs.Count > 0)
            {
                var lastItem = _viewModel.Logs[^1];
                ActivityListBox.ScrollIntoView(lastItem);
            }
        });
    }

    private void AddTask_Click(object sender, RoutedEventArgs e)
    {
        var task = SyncTaskViewModel.CreateNew();
        _viewModel.RegisterTask(task);
        _viewModel.Tasks.Add(task);
        _viewModel.SelectedTask = task;
        _viewModel.RefreshSummary();
        ServerPasswordBox.Password = task.Password ?? string.Empty;
        _viewModel.AddLog(new LogEntry(LogLevel.Info, $"New task added. Current task count: {_viewModel.Tasks.Count}."));
    }

    private void RemoveTask_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedTask is null)
        {
            return;
        }

        var selected = _viewModel.SelectedTask;
        _viewModel.UnregisterTask(selected);
        _viewModel.Tasks.Remove(selected);
        if (_viewModel.Tasks.Count == 0)
        {
            var draftTask = SyncTaskViewModel.CreateNew();
            _viewModel.RegisterTask(draftTask);
            _viewModel.Tasks.Add(draftTask);
        }

        _viewModel.SelectedTask = _viewModel.Tasks.FirstOrDefault();
        _viewModel.RefreshSummary();
        ServerPasswordBox.Password = _viewModel.SelectedTask?.Password ?? string.Empty;
    }

    private async void SaveConfig_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SyncSelectedTaskPasswordFromUi();
            var tasksToSave = _viewModel.GetTrackedTasksSnapshot();
            await _syncManager.SaveAsync(tasksToSave, CancellationToken.None);
            _viewModel.RefreshSummary();
            _viewModel.AddLog(new LogEntry(LogLevel.Success, $"Configuration saved successfully with {tasksToSave.Count} task(s)."));
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void ApplyAndStart_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SyncSelectedTaskPasswordFromUi();
            var tasksToSave = _viewModel.GetTrackedTasksSnapshot();
            await _syncManager.SaveAsync(tasksToSave, CancellationToken.None);
            await _syncManager.StartAsync(tasksToSave, CancellationToken.None);
            _viewModel.RefreshSummary();
            _viewModel.AddLog(new LogEntry(LogLevel.Success, $"Tasks applied and monitoring started for {tasksToSave.Count} task(s)."));
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, exception.Message, "Apply Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void Stop_Click(object sender, RoutedEventArgs e)
    {
        await _syncManager.StopAsync();
        foreach (var task in _viewModel.Tasks)
        {
            task.SetStatus("Stopped");
        }

        _viewModel.AddLog(new LogEntry(LogLevel.Warning, "All watchers stopped."));
    }

    private async void TestConnection_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.SelectedTask is null)
        {
            MessageBox.Show(this, "Select a task first.", "No Task Selected", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            SyncSelectedTaskPasswordFromUi();
            var message = await _syncManager.TestConnectionAsync(_viewModel.SelectedTask.ToConfig(), CancellationToken.None);
            _viewModel.AddLog(new LogEntry(LogLevel.Success, message));
            MessageBox.Show(this, message, "Connection Successful", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception exception)
        {
            _viewModel.AddLog(new LogEntry(LogLevel.Error, exception.Message));
            MessageBox.Show(this, exception.Message, "Connection Failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ServerPasswordBox_OnPasswordChanged(object sender, RoutedEventArgs e)
    {
        SyncSelectedTaskPasswordFromUi();
    }

    private void TasksList_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        ServerPasswordBox.Password = _viewModel.SelectedTask?.Password ?? string.Empty;
    }

    private void SyncSelectedTaskPasswordFromUi()
    {
        if (_viewModel.SelectedTask is null)
        {
            return;
        }

        var password = string.IsNullOrWhiteSpace(ServerPasswordBox.Password) ? null : ServerPasswordBox.Password;
        _viewModel.SelectedTask.Password = password;
        _viewModel.SelectedTask.UsePasswordAuthentication = password is not null;
        _viewModel.RefreshSummary();
    }
}
