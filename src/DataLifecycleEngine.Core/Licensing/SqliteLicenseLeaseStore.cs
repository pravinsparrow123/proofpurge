using System;
using System.IO;
using Microsoft.Data.Sqlite;

namespace DataLifecycleEngine.Core.Licensing;

/// <summary>
/// Persists monotonic last-seen UTC timestamps and cached signed license leases in SQLite
/// to prevent system clock rollback attacks and support offline resilience.
/// </summary>
public sealed class SqliteLicenseLeaseStore : ILicenseLeaseStore
{
    private readonly string _connectionString;

    public SqliteLicenseLeaseStore(string dbPath = "./checkpoints/purge_state.db")
    {
        string fullPath = Path.GetFullPath(dbPath);
        string? dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        _connectionString = $"Data Source={fullPath};";
        EnsureSchema();
    }

    private void EnsureSchema()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            PRAGMA journal_mode=WAL;
            CREATE TABLE IF NOT EXISTS license_state (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                last_seen_utc TEXT NOT NULL,
                cached_token TEXT NULL
            );";
        cmd.ExecuteNonQuery();
    }

    public DateTime? GetLastSeenUtc()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT last_seen_utc FROM license_state WHERE id = 1;";
        var result = cmd.ExecuteScalar() as string;
        return DateTime.TryParse(result, null, System.Globalization.DateTimeStyles.RoundtripKind, out var dt)
            ? dt
            : null;
    }

    public void UpdateLastSeenUtc(DateTime utcNow)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO license_state (id, last_seen_utc)
            VALUES (1, @Now)
            ON CONFLICT(id) DO UPDATE SET
                last_seen_utc = CASE WHEN @Now > license_state.last_seen_utc THEN @Now ELSE license_state.last_seen_utc END;";
        cmd.Parameters.AddWithValue("@Now", utcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }

    public string? GetCachedToken()
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT cached_token FROM license_state WHERE id = 1;";
        return cmd.ExecuteScalar() as string;
    }

    public void SaveCachedToken(string token, DateTime? utcNow = null)
    {
        using var conn = new SqliteConnection(_connectionString);
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO license_state (id, last_seen_utc, cached_token)
            VALUES (1, @Now, @Token)
            ON CONFLICT(id) DO UPDATE SET
                last_seen_utc = CASE WHEN @Now > license_state.last_seen_utc THEN @Now ELSE license_state.last_seen_utc END,
                cached_token = @Token;";
        cmd.Parameters.AddWithValue("@Now", (utcNow ?? DateTime.UtcNow).ToString("O"));
        cmd.Parameters.AddWithValue("@Token", token);
        cmd.ExecuteNonQuery();
    }
}
