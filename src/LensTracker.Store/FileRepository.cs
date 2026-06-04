using LensTracker.Core.Domain;

namespace LensTracker.Store;

public sealed class FileRepository
{
    private readonly SqliteConnectionFactory connectionFactory;

    public FileRepository(SqliteConnectionFactory connectionFactory)
    {
        this.connectionFactory = connectionFactory;
    }

    public IReadOnlyList<TrackedLensFile> ListTrackedFiles(string rootPath, bool includeMissing = false)
    {
        var normalizedRootPath = StorePath.Normalize(rootPath);
        using var connection = connectionFactory.OpenConnection();
        using var command = connection.CreateCommand(
            """
            SELECT
                lf.id,
                lf.root_path,
                lf.role,
                lf.lens_key_candidate,
                lf.size_bytes,
                lf.last_modified_at,
                lf.sha256_hash,
                lf.fingerprint_scanned_at,
                lfp.absolute_path,
                lfp.normalized_path,
                lfp.file_name,
                lfp.first_seen_at,
                lfp.last_seen_at,
                lfp.missing_at,
                lfp.is_active
            FROM lens_files lf
            INNER JOIN lens_file_paths lfp ON lfp.file_id = lf.id
            WHERE lf.normalized_root_path = $normalizedRootPath
                AND ($includeMissing = 1 OR (lfp.is_active = 1 AND lfp.missing_at IS NULL))
            ORDER BY lfp.absolute_path COLLATE NOCASE, lfp.absolute_path;
            """);
        command.AddParameter("$normalizedRootPath", normalizedRootPath);
        command.AddParameter("$includeMissing", includeMissing ? 1 : 0);

        var files = new List<TrackedLensFile>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var fingerprint = new FileFingerprint(
                reader.GetRequiredInt64("size_bytes"),
                StoreDateTime.Parse(reader.GetRequiredString("last_modified_at")),
                reader.GetRequiredString("sha256_hash"),
                StoreDateTime.Parse(reader.GetRequiredString("fingerprint_scanned_at")));

            files.Add(new TrackedLensFile(
                reader.GetRequiredString("id"),
                reader.GetRequiredString("root_path"),
                Enum.Parse<LensFileRole>(reader.GetRequiredString("role")),
                reader.GetRequiredString("absolute_path"),
                reader.GetRequiredString("normalized_path"),
                reader.GetRequiredString("file_name"),
                fingerprint,
                reader.GetNullableString("lens_key_candidate"),
                StoreDateTime.Parse(reader.GetRequiredString("first_seen_at")),
                StoreDateTime.Parse(reader.GetRequiredString("last_seen_at")),
                ReadNullableDateTimeOffset(reader.GetNullableString("missing_at")),
                reader.GetRequiredBoolean("is_active")));
        }

        return files;
    }

    private static DateTimeOffset? ReadNullableDateTimeOffset(string? value)
    {
        return value is null ? null : StoreDateTime.Parse(value);
    }
}
