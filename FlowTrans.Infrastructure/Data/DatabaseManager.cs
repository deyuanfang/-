using Microsoft.Data.Sqlite;

namespace FlowTrans.Infrastructure.Data;

/// <summary>
/// SQLite 数据库初始化和管理
/// </summary>
public class DatabaseManager : IDisposable
{
    private readonly string _connectionString;

    public DatabaseManager(string dbPath)
    {
        _connectionString = $"Data Source={dbPath}";
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        // 翻译缓存表
        using var cmd = connection.CreateCommand();
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS translation_cache (
                id TEXT PRIMARY KEY,
                source_text TEXT NOT NULL,
                translated_text TEXT NOT NULL,
                source_lang TEXT NOT NULL,
                target_lang TEXT NOT NULL,
                engine_name TEXT NOT NULL,
                created_at INTEGER NOT NULL,
                last_accessed_at INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS idx_cache_lookup
                ON translation_cache(source_lang, target_lang);
            CREATE INDEX IF NOT EXISTS idx_cache_access
                ON translation_cache(last_accessed_at);";
        cmd.ExecuteNonQuery();

        // 配置表
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS config (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL,
                updated_at INTEGER NOT NULL
            );";
        cmd.ExecuteNonQuery();

        // 翻译历史表
        cmd.CommandText = @"
            CREATE TABLE IF NOT EXISTS translation_history (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                source_text TEXT NOT NULL,
                translated_text TEXT NOT NULL,
                source_lang TEXT NOT NULL,
                target_lang TEXT NOT NULL,
                engine_name TEXT NOT NULL,
                created_at INTEGER NOT NULL
            );";
        cmd.ExecuteNonQuery();
    }

    /// <summary>获取数据库连接</summary>
    public SqliteConnection CreateConnection()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
    }
}
