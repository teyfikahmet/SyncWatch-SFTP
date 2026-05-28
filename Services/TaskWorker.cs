using System.Collections.Concurrent;
using System.IO;
using FileWatcher.Models;
using Renci.SshNet.Common;

namespace FileWatcher.Services;

public sealed class TaskWorker : IAsyncDisposable
{
    private readonly SyncTaskConfig _config;
    private readonly AppLogger _logger;
    private readonly IgnoreMatcher _ignoreMatcher;
    private readonly SftpUploader _uploader;
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _pendingUploads = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeSpan _debounceDelay = TimeSpan.FromMilliseconds(500);
    private FileSystemWatcher? _watcher;
    private bool _started;

    public TaskWorker(SyncTaskConfig config, AppLogger logger)
    {
        _config = config;
        _logger = logger;
        _ignoreMatcher = new IgnoreMatcher(config.IgnoreList);
        _uploader = new SftpUploader(config, logger);
    }

    public string TaskName => _config.TaskName;

    public event EventHandler<string>? StatusChanged;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (_started)
        {
            return;
        }

        ValidateConfiguration();

        _watcher = new FileSystemWatcher(_config.LocalPath)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.CreationTime | NotifyFilters.DirectoryName,
            Filter = "*.*",
            EnableRaisingEvents = false
        };

        _watcher.Changed += OnChanged;
        _watcher.Created += OnChanged;
        _watcher.Renamed += OnRenamed;
        _watcher.Error += OnError;
        _watcher.EnableRaisingEvents = true;

        _started = true;
        UpdateStatus("Watching");
        _logger.Info($"[{_config.TaskName}] Watching '{_config.LocalPath}' -> '{_config.RemotePath}' on {_config.Host}:{_config.Port}");

        await Task.CompletedTask;
        cancellationToken.ThrowIfCancellationRequested();
    }

    private void OnChanged(object sender, FileSystemEventArgs eventArgs)
    {
        if (Directory.Exists(eventArgs.FullPath))
        {
            return;
        }

        QueueUpload(eventArgs.FullPath);
    }

    private void OnRenamed(object sender, RenamedEventArgs eventArgs)
    {
        if (Directory.Exists(eventArgs.FullPath))
        {
            return;
        }

        QueueUpload(eventArgs.FullPath);
    }

    private void OnError(object sender, ErrorEventArgs eventArgs)
    {
        UpdateStatus("Watcher Error");
        _logger.Error($"[{_config.TaskName}] Watcher error: {eventArgs.GetException().Message}");
    }

    private void QueueUpload(string fullPath)
    {
        var normalizedFullPath = Path.GetFullPath(fullPath);
        UpdateStatus("Processing change");
        if (_pendingUploads.TryRemove(normalizedFullPath, out var existingTokenSource))
        {
            existingTokenSource.Cancel();
            existingTokenSource.Dispose();
        }

        var currentTokenSource = new CancellationTokenSource();
        _pendingUploads[normalizedFullPath] = currentTokenSource;
        _ = ProcessDebouncedUploadAsync(normalizedFullPath, currentTokenSource);
    }

    private async Task ProcessDebouncedUploadAsync(string fullPath, CancellationTokenSource tokenSource)
    {
        try
        {
            await Task.Delay(_debounceDelay, tokenSource.Token);

            if (!_pendingUploads.TryGetValue(fullPath, out var activeTokenSource) || !ReferenceEquals(activeTokenSource, tokenSource))
            {
                return;
            }

            var relativePath = Path.GetRelativePath(_config.LocalPath, fullPath);
            var normalizedRelativePath = IgnoreMatcher.NormalizeRelativePath(relativePath);

            if (_ignoreMatcher.IsIgnored(normalizedRelativePath))
            {
                _logger.Warning($"[{_config.TaskName}] Ignored '{normalizedRelativePath}'.");
                return;
            }

            if (!File.Exists(fullPath))
            {
                _logger.Warning($"[{_config.TaskName}] Skipped '{normalizedRelativePath}' because it no longer exists.");
                return;
            }

            await WaitForFileReadyAsync(fullPath, tokenSource.Token);

            var remoteFilePath = CombineRemotePath(_config.RemotePath, normalizedRelativePath);
            await _uploader.UploadFileAsync(fullPath, remoteFilePath, tokenSource.Token);
            UpdateStatus("Watching");
            _logger.Success($"[{_config.TaskName}] Uploaded '{normalizedRelativePath}' to '{remoteFilePath}'.");
        }
        catch (OperationCanceledException)
        {
            // A newer watcher event replaced this scheduled upload.
        }
        catch (SshConnectionException exception)
        {
            UpdateStatus("Disconnected");
            _logger.Error($"[{_config.TaskName}] Connection lost while uploading '{Path.GetFileName(fullPath)}': {exception.Message}");
        }
        catch (Exception exception)
        {
            UpdateStatus("Upload Error");
            _logger.Error($"[{_config.TaskName}] Upload failed for '{fullPath}': {exception.Message}");
        }
        finally
        {
            if (_pendingUploads.TryGetValue(fullPath, out var activeTokenSource) && ReferenceEquals(activeTokenSource, tokenSource))
            {
                _pendingUploads.TryRemove(fullPath, out _);
            }

            tokenSource.Dispose();
        }
    }

    private static async Task WaitForFileReadyAsync(string filePath, CancellationToken cancellationToken)
    {
        const int maxAttempts = 20;

        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                await using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
                return;
            }
            catch (IOException) when (attempt < maxAttempts - 1)
            {
                await Task.Delay(250, cancellationToken);
            }
        }
    }

    private static string CombineRemotePath(string remoteRoot, string relativePath)
    {
        var normalizedRoot = remoteRoot.Replace('\\', '/').TrimEnd('/');
        var normalizedRelativePath = relativePath.Replace('\\', '/').TrimStart('/');

        if (string.IsNullOrWhiteSpace(normalizedRoot))
        {
            return "/" + normalizedRelativePath;
        }

        if (!normalizedRoot.StartsWith('/'))
        {
            normalizedRoot = "/" + normalizedRoot;
        }

        return $"{normalizedRoot}/{normalizedRelativePath}";
    }

    private void ValidateConfiguration()
    {
        if (string.IsNullOrWhiteSpace(_config.TaskName))
        {
            throw new InvalidOperationException("TaskName cannot be empty.");
        }

        if (string.IsNullOrWhiteSpace(_config.LocalPath))
        {
            throw new InvalidOperationException($"Task '{_config.TaskName}' has an empty LocalPath.");
        }

        if (!Directory.Exists(_config.LocalPath))
        {
            throw new DirectoryNotFoundException($"Task '{_config.TaskName}' local path '{_config.LocalPath}' does not exist.");
        }

        if (string.IsNullOrWhiteSpace(_config.RemotePath))
        {
            throw new InvalidOperationException($"Task '{_config.TaskName}' has an empty RemotePath.");
        }

        if (string.IsNullOrWhiteSpace(_config.Host))
        {
            throw new InvalidOperationException($"Task '{_config.TaskName}' has an empty Host.");
        }

        if (string.IsNullOrWhiteSpace(_config.Username))
        {
            throw new InvalidOperationException($"Task '{_config.TaskName}' has an empty Username.");
        }

        if (string.IsNullOrWhiteSpace(_config.Password) && string.IsNullOrWhiteSpace(_config.PrivateKeyPath))
        {
            throw new InvalidOperationException($"Task '{_config.TaskName}' must define a password or a private key path.");
        }
    }

    private void UpdateStatus(string status)
    {
        StatusChanged?.Invoke(this, status);
    }

    public async ValueTask DisposeAsync()
    {
        if (_watcher is not null)
        {
            _watcher.EnableRaisingEvents = false;
            _watcher.Changed -= OnChanged;
            _watcher.Created -= OnChanged;
            _watcher.Renamed -= OnRenamed;
            _watcher.Error -= OnError;
            _watcher.Dispose();
            _watcher = null;
        }

        foreach (var pendingUpload in _pendingUploads)
        {
            pendingUpload.Value.Cancel();
            pendingUpload.Value.Dispose();
        }

        _pendingUploads.Clear();
        _uploader.Dispose();
        UpdateStatus("Stopped");
        await Task.CompletedTask;
    }
}
