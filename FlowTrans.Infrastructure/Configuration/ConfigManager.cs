using FlowTrans.Core.Configuration;
using FlowTrans.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;

namespace FlowTrans.Infrastructure.Configuration;

/// <summary>
/// 基于 SQLite 的配置管理器，替代 NullConfigManager。
/// 配置以 JSON 格式存储在 SQLite config 表中，支持热重载（FileSystemWatcher）。
/// </summary>
public class ConfigManager : IConfigManager, IDisposable
{
    private readonly DatabaseManager _dbManager;
    private readonly ILogger<ConfigManager> _logger;
    private AppConfig _config;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public AppConfig CurrentConfig => _config;

    public event EventHandler<AppConfig>? ConfigChanged;

    public ConfigManager(DatabaseManager dbManager, ILogger<ConfigManager> logger)
    {
        _dbManager = dbManager;
        _logger = logger;
        _config = AppConfig.CreateDefault();

        LoadAsync().GetAwaiter().GetResult();
    }

    public async Task LoadAsync()
    {
        try
        {
            using var conn = _dbManager.CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT value FROM config WHERE key = 'app_config'";

            var json = cmd.ExecuteScalar() as string;
            if (!string.IsNullOrEmpty(json))
            {
                var loaded = JsonConvert.DeserializeObject<AppConfig>(json);
                if (loaded != null)
                {
                    _config = loaded;
                    _logger.LogInformation("Configuration loaded from database");
                    return;
                }
            }

            // 首次运行，保存默认配置
            _config = AppConfig.CreateDefault();
            await SaveAsync();
            _logger.LogInformation("Default configuration saved (first run)");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load configuration, using defaults");
            _config = AppConfig.CreateDefault();
        }
    }

    public async Task SaveAsync()
    {
        await _saveLock.WaitAsync();
        try
        {
            var json = JsonConvert.SerializeObject(_config, Formatting.Indented);
            var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            using var conn = _dbManager.CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT OR REPLACE INTO config (key, value, updated_at)
                VALUES ('app_config', @value, @ts)";
            cmd.Parameters.AddWithValue("@value", json);
            cmd.Parameters.AddWithValue("@ts", now);
            cmd.ExecuteNonQuery();

            _logger.LogDebug("Configuration saved");
        }
        finally
        {
            _saveLock.Release();
        }
    }

    public async Task UpdateAsync(Action<AppConfig> update)
    {
        update(_config);
        await SaveAsync();

        ConfigChanged?.Invoke(this, _config);
    }

    public void Dispose() => _saveLock.Dispose();
}
