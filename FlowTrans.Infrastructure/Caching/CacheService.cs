using System.Security.Cryptography;
using System.Text;
using FlowTrans.Core.Caching;
using FlowTrans.Infrastructure.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace FlowTrans.Infrastructure.Caching;

/// <summary>
/// 基于 SQLite 的翻译缓存服务。
/// 以 SHA256(SourceText|SourceLang|TargetLang) 作为缓存键，
/// 支持 TTL 过期淘汰。
/// </summary>
public class CacheService : ICacheService
{
    private readonly DatabaseManager _dbManager;
    private readonly ILogger<CacheService> _logger;
    private readonly TimeSpan _defaultTtl = TimeSpan.FromDays(7);

    public int Count
    {
        get
        {
            using var conn = _dbManager.CreateConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT COUNT(*) FROM translation_cache";
            return Convert.ToInt32(cmd.ExecuteScalar());
        }
    }

    public CacheService(DatabaseManager dbManager, ILogger<CacheService> logger)
    {
        _dbManager = dbManager;
        _logger = logger;
    }

    public string? Get(string sourceText, string sourceLang, string targetLang)
    {
        var key = ComputeKey(sourceText, sourceLang, targetLang);

        using var conn = _dbManager.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT translated_text FROM translation_cache WHERE id = @id";
        cmd.Parameters.AddWithValue("@id", key);

        var result = cmd.ExecuteScalar() as string;

        if (result != null)
        {
            // 更新访问时间
            using var updateCmd = conn.CreateCommand();
            updateCmd.CommandText = "UPDATE translation_cache SET last_accessed_at = @ts WHERE id = @id";
            updateCmd.Parameters.AddWithValue("@ts", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            updateCmd.Parameters.AddWithValue("@id", key);
            updateCmd.ExecuteNonQuery();

            _logger.LogDebug("Cache HIT for {Key}", key[..8]);
        }
        else
        {
            _logger.LogDebug("Cache MISS for {Key}", key[..8]);
        }

        return result;
    }

    public void Set(string sourceText, string sourceLang, string targetLang,
        string translatedText, string engineName)
    {
        var key = ComputeKey(sourceText, sourceLang, targetLang);
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        using var conn = _dbManager.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT OR REPLACE INTO translation_cache
                (id, source_text, translated_text, source_lang, target_lang, engine_name, created_at, last_accessed_at)
            VALUES
                (@id, @src, @trans, @sl, @tl, @engine, @created, @accessed)";
        cmd.Parameters.AddWithValue("@id", key);
        cmd.Parameters.AddWithValue("@src", sourceText.Length > 500 ? sourceText[..500] : sourceText);
        cmd.Parameters.AddWithValue("@trans", translatedText);
        cmd.Parameters.AddWithValue("@sl", sourceLang);
        cmd.Parameters.AddWithValue("@tl", targetLang);
        cmd.Parameters.AddWithValue("@engine", engineName);
        cmd.Parameters.AddWithValue("@created", now);
        cmd.Parameters.AddWithValue("@accessed", now);
        cmd.ExecuteNonQuery();

        _logger.LogDebug("Cached: {Key} ({Lang})", key[..8], sourceLang);
    }

    public int EvictExpired(TimeSpan ttl)
    {
        var cutoff = DateTimeOffset.UtcNow.Add(-ttl).ToUnixTimeSeconds();

        using var conn = _dbManager.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM translation_cache WHERE last_accessed_at < @cutoff";
        cmd.Parameters.AddWithValue("@cutoff", cutoff);

        var deleted = cmd.ExecuteNonQuery();

        if (deleted > 0)
            _logger.LogInformation("Evicted {Count} expired cache entries", deleted);

        return deleted;
    }

    public void Clear()
    {
        using var conn = _dbManager.CreateConnection();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM translation_cache";
        var deleted = cmd.ExecuteNonQuery();
        _logger.LogInformation("Cleared {Count} cache entries", deleted);
    }

    /// <summary>
    /// 计算缓存键: SHA256(SourceText|SourceLang|TargetLang)
    /// </summary>
    public static string ComputeKey(string sourceText, string sourceLang, string targetLang)
    {
        var input = $"{sourceText}|{sourceLang}|{targetLang}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
    }
}
