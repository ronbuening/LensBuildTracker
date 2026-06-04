using Microsoft.Data.Sqlite;

namespace LensTracker.Store;

public sealed class MigrationRunner
{
    private static readonly IReadOnlyList<Migration> Migrations =
    [
        new(
            "001",
            "create_phase3_persistence_schema",
            """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                applied_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS settings (
                key TEXT PRIMARY KEY,
                value_json TEXT NOT NULL,
                updated_at TEXT NOT NULL
            );

            CREATE TABLE IF NOT EXISTS lens_records (
                id TEXT PRIMARY KEY,
                normalized_lens_key TEXT NOT NULL,
                display_name TEXT NOT NULL,
                deployment_status TEXT NOT NULL,
                notes TEXT NULL,
                first_seen_at TEXT NOT NULL,
                last_seen_at TEXT NOT NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS ux_lens_records_normalized_lens_key
                ON lens_records(normalized_lens_key);

            CREATE TABLE IF NOT EXISTS lens_files (
                id TEXT PRIMARY KEY,
                root_path TEXT NOT NULL,
                normalized_root_path TEXT NOT NULL,
                role TEXT NOT NULL,
                file_name TEXT NOT NULL,
                lens_key_candidate TEXT NULL,
                size_bytes INTEGER NOT NULL,
                last_modified_at TEXT NOT NULL,
                sha256_hash TEXT NOT NULL,
                fingerprint_scanned_at TEXT NOT NULL,
                first_seen_at TEXT NOT NULL,
                last_seen_at TEXT NOT NULL,
                missing_at TEXT NULL,
                classification_confidence REAL NOT NULL DEFAULT 1.0
            );

            CREATE INDEX IF NOT EXISTS ix_lens_files_root
                ON lens_files(normalized_root_path);

            CREATE INDEX IF NOT EXISTS ix_lens_files_fingerprint
                ON lens_files(normalized_root_path, role, size_bytes, last_modified_at, sha256_hash);

            CREATE TABLE IF NOT EXISTS lens_file_paths (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                file_id TEXT NOT NULL REFERENCES lens_files(id) ON DELETE CASCADE,
                absolute_path TEXT NOT NULL,
                normalized_path TEXT NOT NULL,
                file_name TEXT NOT NULL,
                first_seen_at TEXT NOT NULL,
                last_seen_at TEXT NOT NULL,
                missing_at TEXT NULL,
                is_active INTEGER NOT NULL,
                UNIQUE(file_id, normalized_path)
            );

            CREATE INDEX IF NOT EXISTS ix_lens_file_paths_normalized_path
                ON lens_file_paths(normalized_path);

            CREATE INDEX IF NOT EXISTS ix_lens_file_paths_file_id
                ON lens_file_paths(file_id);

            CREATE TABLE IF NOT EXISTS lens_file_links (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                lens_id TEXT NOT NULL REFERENCES lens_records(id) ON DELETE CASCADE,
                file_id TEXT NOT NULL REFERENCES lens_files(id) ON DELETE CASCADE,
                link_type TEXT NOT NULL,
                confidence REAL NOT NULL,
                is_manual INTEGER NOT NULL,
                is_active INTEGER NOT NULL,
                created_at TEXT NOT NULL,
                updated_at TEXT NOT NULL,
                UNIQUE(lens_id, file_id, link_type, is_manual)
            );

            CREATE INDEX IF NOT EXISTS ix_lens_file_links_lens
                ON lens_file_links(lens_id, is_active);

            CREATE INDEX IF NOT EXISTS ix_lens_file_links_file
                ON lens_file_links(file_id, is_active);

            CREATE TABLE IF NOT EXISTS patent_references (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                lens_id TEXT NULL REFERENCES lens_records(id) ON DELETE CASCADE,
                file_id TEXT NULL REFERENCES lens_files(id) ON DELETE CASCADE,
                raw_text TEXT NOT NULL,
                normalized_value TEXT NOT NULL,
                jurisdiction TEXT NOT NULL,
                kind_code TEXT NULL,
                source_file TEXT NOT NULL,
                confidence REAL NOT NULL,
                example_label TEXT NULL,
                created_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_patent_references_lens
                ON patent_references(lens_id);

            CREATE INDEX IF NOT EXISTS ix_patent_references_file
                ON patent_references(file_id);

            CREATE TABLE IF NOT EXISTS lifecycle_snapshots (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                lens_id TEXT NOT NULL REFERENCES lens_records(id) ON DELETE CASCADE,
                stage TEXT NOT NULL,
                health TEXT NOT NULL,
                next_action TEXT NOT NULL,
                file_count INTEGER NOT NULL,
                warning_count INTEGER NOT NULL,
                error_count INTEGER NOT NULL,
                input_fingerprint TEXT NOT NULL,
                computed_at TEXT NOT NULL,
                saved_at TEXT NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_lifecycle_snapshots_lens
                ON lifecycle_snapshots(lens_id, id DESC);

            CREATE TABLE IF NOT EXISTS validation_messages (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                lifecycle_snapshot_id INTEGER NOT NULL REFERENCES lifecycle_snapshots(id) ON DELETE CASCADE,
                file_id TEXT NULL REFERENCES lens_files(id) ON DELETE SET NULL,
                severity TEXT NOT NULL,
                code TEXT NOT NULL,
                message TEXT NOT NULL,
                file_path TEXT NULL,
                evidence_json TEXT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_validation_messages_snapshot
                ON validation_messages(lifecycle_snapshot_id);
            """),
    ];

    private readonly SqliteConnectionFactory connectionFactory;

    public MigrationRunner(SqliteConnectionFactory connectionFactory)
    {
        this.connectionFactory = connectionFactory;
    }

    public void ApplyMigrations()
    {
        using var connection = connectionFactory.OpenConnection();
        EnsureMigrationTable(connection);

        foreach (var migration in Migrations)
        {
            if (IsApplied(connection, migration.Id))
            {
                continue;
            }

            using var transaction = connection.BeginTransaction();
            using (var command = connection.CreateCommand(migration.Sql, transaction))
            {
                command.ExecuteNonQuery();
            }

            using (var insertCommand = connection.CreateCommand(
                """
                INSERT INTO schema_migrations (id, name, applied_at)
                VALUES ($id, $name, $appliedAt);
                """,
                transaction))
            {
                insertCommand.AddParameter("$id", migration.Id);
                insertCommand.AddParameter("$name", migration.Name);
                insertCommand.AddParameter("$appliedAt", StoreDateTime.Format(DateTimeOffset.UtcNow));
                insertCommand.ExecuteNonQuery();
            }

            transaction.Commit();
        }
    }

    private static void EnsureMigrationTable(SqliteConnection connection)
    {
        using var command = connection.CreateCommand(
            """
            CREATE TABLE IF NOT EXISTS schema_migrations (
                id TEXT PRIMARY KEY,
                name TEXT NOT NULL,
                applied_at TEXT NOT NULL
            );
            """);
        command.ExecuteNonQuery();
    }

    private static bool IsApplied(SqliteConnection connection, string id)
    {
        using var command = connection.CreateCommand(
            """
            SELECT COUNT(1)
            FROM schema_migrations
            WHERE id = $id;
            """);
        command.AddParameter("$id", id);
        return Convert.ToInt64(command.ExecuteScalar()) > 0;
    }

    private sealed record Migration(string Id, string Name, string Sql);
}
