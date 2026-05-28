using FileWatcher.Models;
using System.IO;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace FileWatcher.Services;

public sealed class SftpUploader : IDisposable
{
    private readonly SyncTaskConfig _config;
    private readonly AppLogger _logger;
    private readonly SemaphoreSlim _connectionLock = new(1, 1);
    private readonly SemaphoreSlim _uploadLock = new(1, 1);
    private SftpClient? _client;
    private bool _disposed;

    public SftpUploader(SyncTaskConfig config, AppLogger logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task UploadFileAsync(string localFilePath, string remoteFilePath, CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        await _uploadLock.WaitAsync(cancellationToken);

        try
        {
            await EnsureConnectedAsync(cancellationToken);
            await EnsureRemoteDirectoryAsync(Path.GetDirectoryName(remoteFilePath)?.Replace('\\', '/') ?? "/", cancellationToken);

            await using var localStream = new FileStream(localFilePath, FileMode.Open, FileAccess.Read, FileShare.Read, 64 * 1024, FileOptions.SequentialScan);
            _client!.UploadFile(localStream, remoteFilePath.Replace('\\', '/'), true);
        }
        catch (SshConnectionException)
        {
            ResetClient();
            throw;
        }
        catch (SshException)
        {
            ResetClient();
            throw;
        }
        finally
        {
            _uploadLock.Release();
        }
    }

    public async Task TestConnectionAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        await EnsureConnectedAsync(cancellationToken);
    }

    private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
    {
        if (_client is { IsConnected: true })
        {
            return;
        }

        await _connectionLock.WaitAsync(cancellationToken);
        try
        {
            if (_client is { IsConnected: true })
            {
                return;
            }

            ResetClient();
            _client = CreateClient();
            _client.Connect();
            _logger.Success($"[{_config.TaskName}] Connected to {_config.Host}:{_config.Port} via SFTP.");
        }
        finally
        {
            _connectionLock.Release();
        }
    }

    private async Task EnsureRemoteDirectoryAsync(string remoteDirectory, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalized = NormalizeRemoteDirectory(remoteDirectory);
        if (normalized == "/")
        {
            return;
        }

        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = string.Empty;

        foreach (var segment in segments)
        {
            cancellationToken.ThrowIfCancellationRequested();
            current += "/" + segment;
            if (_client!.Exists(current))
            {
                continue;
            }

            _client.CreateDirectory(current);
        }
    }

    private SftpClient CreateClient()
    {
        var authenticationMethods = new List<AuthenticationMethod>();

        if (!string.IsNullOrWhiteSpace(_config.PrivateKeyPath))
        {
            authenticationMethods.Add(new PrivateKeyAuthenticationMethod(
                _config.Username,
                new PrivateKeyFile(_config.PrivateKeyPath)));
        }

        if (!string.IsNullOrWhiteSpace(_config.Password))
        {
            authenticationMethods.Add(new PasswordAuthenticationMethod(_config.Username, _config.Password));
        }

        if (authenticationMethods.Count == 0)
        {
            throw new InvalidOperationException($"Task '{_config.TaskName}' must define either Password or PrivateKeyPath.");
        }

        var connectionInfo = new ConnectionInfo(_config.Host, _config.Port, _config.Username, authenticationMethods.ToArray())
        {
            Timeout = TimeSpan.FromSeconds(15)
        };

        return new SftpClient(connectionInfo)
        {
            KeepAliveInterval = TimeSpan.FromSeconds(30),
            OperationTimeout = TimeSpan.FromSeconds(30)
        };
    }

    private static string NormalizeRemoteDirectory(string remoteDirectory)
    {
        var normalized = remoteDirectory.Replace('\\', '/');
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return "/";
        }

        if (!normalized.StartsWith('/'))
        {
            normalized = "/" + normalized;
        }

        while (normalized.Contains("//", StringComparison.Ordinal))
        {
            normalized = normalized.Replace("//", "/", StringComparison.Ordinal);
        }

        return normalized.TrimEnd('/');
    }

    private void ResetClient()
    {
        if (_client is null)
        {
            return;
        }

        try
        {
            if (_client.IsConnected)
            {
                _client.Disconnect();
            }
        }
        catch
        {
            // Intentionally ignored during cleanup.
        }

        _client.Dispose();
        _client = null;
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        ResetClient();
        _connectionLock.Dispose();
        _uploadLock.Dispose();
    }
}
