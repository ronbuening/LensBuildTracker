using Microsoft.Data.Sqlite;

namespace LensTracker.Store;

internal static class SqliteCommandExtensions
{
    public static SqliteCommand CreateCommand(
        this SqliteConnection connection,
        string commandText,
        SqliteTransaction? transaction = null)
    {
        var command = connection.CreateCommand();
        command.CommandText = commandText;
        command.Transaction = transaction;
        return command;
    }

    public static SqliteCommand AddParameter(this SqliteCommand command, string name, object? value)
    {
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    public static string GetRequiredString(this SqliteDataReader reader, string columnName)
    {
        return reader.GetString(reader.GetOrdinal(columnName));
    }

    public static string? GetNullableString(this SqliteDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal)
            ? null
            : reader.GetString(ordinal);
    }

    public static long GetRequiredInt64(this SqliteDataReader reader, string columnName)
    {
        return reader.GetInt64(reader.GetOrdinal(columnName));
    }

    public static double GetRequiredDouble(this SqliteDataReader reader, string columnName)
    {
        return reader.GetDouble(reader.GetOrdinal(columnName));
    }

    public static bool GetRequiredBoolean(this SqliteDataReader reader, string columnName)
    {
        return reader.GetInt64(reader.GetOrdinal(columnName)) != 0;
    }
}
