using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.IO;
using FileWatcher.Models;

namespace FileWatcher.Services;

public sealed class ConfigManager
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private readonly string _configPath;
    private readonly AppLogger _logger;
    private readonly SemaphoreSlim _fileLock = new(1, 1);

    public ConfigManager(AppLogger logger, string? configPath = null)
    {
        _logger = logger;
        _configPath = configPath ?? BuildDefaultConfigPath();
    }

    public string ConfigPath => _configPath;

    public async Task<AppConfig> LoadAsync(CancellationToken cancellationToken)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            await EnsureConfigAvailableAsync(cancellationToken);

            if (!File.Exists(_configPath))
            {
                var defaultConfig = CreateDefaultConfig();
                await SaveInternalAsync(defaultConfig, cancellationToken);
                _logger.Warning($"config.json was missing. A sample configuration was created at '{_configPath}'.");
                return defaultConfig;
            }

            AppConfig config;
            await using (var stream = new FileStream(_configPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                config = await JsonSerializer.DeserializeAsync<AppConfig>(stream, JsonOptions, cancellationToken) ?? new AppConfig();
            }

            Normalize(config);

            await SaveInternalAsync(config, cancellationToken);
            return config;
        }
        finally
        {
            _fileLock.Release();
        }
    }

    public async Task SaveAsync(AppConfig config, CancellationToken cancellationToken)
    {
        await _fileLock.WaitAsync(cancellationToken);
        try
        {
            await SaveInternalAsync(config, cancellationToken);
        }
        finally
        {
            _fileLock.Release();
        }
    }

    private async Task SaveInternalAsync(AppConfig config, CancellationToken cancellationToken)
    {
        Normalize(config);
        var directory = Path.GetDirectoryName(_configPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = _configPath + ".tmp";
        await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(stream, config, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }

        File.Move(tempPath, _configPath, true);
        _logger.Info($"Saved {config.Tasks.Count} task(s) to '{_configPath}'.");
    }

    private async Task EnsureConfigAvailableAsync(CancellationToken cancellationToken)
    {
        if (File.Exists(_configPath))
        {
            return;
        }

        var legacyCandidates = new[]
        {
            Path.Combine(AppContext.BaseDirectory, "config.json"),
            Path.Combine(Environment.CurrentDirectory, "config.json")
        }
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .Where(File.Exists)
        .Where(path => !string.Equals(path, _configPath, StringComparison.OrdinalIgnoreCase))
        .ToList();

        if (legacyCandidates.Count == 0)
        {
            return;
        }

        var sourcePath = legacyCandidates[0];
        var directory = Path.GetDirectoryName(_configPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var source = File.OpenRead(sourcePath);
        await using var destination = File.Create(_configPath);
        await source.CopyToAsync(destination, cancellationToken);
        _logger.Info($"Migrated config.json to '{_configPath}'.");
    }

    private static string BuildDefaultConfigPath() => Path.Combine(AppContext.BaseDirectory, "config.json");

    private static AppConfig CreateDefaultConfig()
    {
        return new AppConfig
        {
            Tasks = []
        };
    }

    private static void Normalize(AppConfig config)
    {
        config.Tasks ??= [];

        foreach (var task in config.Tasks)
        {
            task.Normalize();
        }
    }
}
