using System.Text.Json;

namespace LensTracker.Store;

public sealed class SettingsRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = false,
    };

    private readonly SqliteConnectionFactory connectionFactory;

    public SettingsRepository(SqliteConnectionFactory connectionFactory)
    {
        this.connectionFactory = connectionFactory;
    }

    public T? Get<T>(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        using var connection = connectionFactory.OpenConnection();
        using var command = connection.CreateCommand(
            """
            SELECT value_json
            FROM settings
            WHERE key = $key;
            """);
        command.AddParameter("$key", key);

        var value = command.ExecuteScalar();
        return value is null or DBNull
            ? default
            : JsonSerializer.Deserialize<T>((string)value, JsonOptions);
    }

    public void Set<T>(string key, T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);

        using var connection = connectionFactory.OpenConnection();
        using var command = connection.CreateCommand(
            """
            INSERT INTO settings (key, value_json, updated_at)
            VALUES ($key, $valueJson, $updatedAt)
            ON CONFLICT(key) DO UPDATE SET
                value_json = excluded.value_json,
                updated_at = excluded.updated_at;
            """);
        command.AddParameter("$key", key);
        command.AddParameter("$valueJson", JsonSerializer.Serialize(value, JsonOptions));
        command.AddParameter("$updatedAt", StoreDateTime.Format(DateTimeOffset.UtcNow));
        command.ExecuteNonQuery();
    }
}
