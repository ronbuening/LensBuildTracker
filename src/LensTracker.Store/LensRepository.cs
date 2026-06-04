using System.Security.Cryptography;
using System.Text;
using LensTracker.Core.Domain;
using LensTracker.Core.Scanning;
using Microsoft.Data.Sqlite;

namespace LensTracker.Store;

public sealed class LensRepository
{
    private const string InferredLinkType = "inferred";

    private readonly SqliteConnectionFactory connectionFactory;

    public LensRepository(SqliteConnectionFactory connectionFactory)
    {
        this.connectionFactory = connectionFactory;
    }

    public void SaveScanResult(StagingFolderScanResult result)
    {
        var rootPath = Path.GetFullPath(result.RootPath);
        var normalizedRootPath = StorePath.Normalize(rootPath);
        var scannedAt = result.ScannedAt;

        using var connection = connectionFactory.OpenConnection();
        using var transaction = connection.BeginTransaction();

        var currentFiles = GetUniqueScannedFiles(result);
        var fileIdsByNormalizedPath = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var file in currentFiles)
        {
            var fileId = PersistScannedFile(
                connection,
                transaction,
                rootPath,
                normalizedRootPath,
                file,
                scannedAt);

            fileIdsByNormalizedPath[StorePath.Normalize(file.AbsolutePath)] = fileId;
        }

        MarkMissingFilesNotSeen(
            connection,
            transaction,
            normalizedRootPath,
            fileIdsByNormalizedPath.Keys.ToHashSet(StringComparer.Ordinal),
            scannedAt);

        var lensIds = result.Lenses
            .Select(lens => lens.Id)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        foreach (var lens in result.Lenses)
        {
            UpsertLens(connection, transaction, lens, scannedAt);
            ReplaceLensReferences(connection, transaction, lens, scannedAt);
        }

        DeactivateInferredLinks(connection, transaction, lensIds, scannedAt);

        foreach (var lens in result.Lenses)
        {
            foreach (var file in GetUniqueFiles(lens.Files))
            {
                var normalizedPath = StorePath.Normalize(file.AbsolutePath);
                if (fileIdsByNormalizedPath.TryGetValue(normalizedPath, out var fileId))
                {
                    UpsertInferredLink(connection, transaction, lens.Id, fileId, scannedAt);
                }
            }

            InsertLifecycleSnapshot(connection, transaction, lens, fileIdsByNormalizedPath, scannedAt);
        }

        transaction.Commit();
    }

    public IReadOnlyList<LensRecord> ListCurrentLenses()
    {
        using var connection = connectionFactory.OpenConnection();
        using var command = connection.CreateCommand(
            """
            SELECT
                lr.id,
                lr.normalized_lens_key,
                lr.display_name,
                lr.deployment_status
            FROM lens_records lr
            WHERE EXISTS (
                SELECT 1
                FROM lifecycle_snapshots ls
                WHERE ls.lens_id = lr.id
            )
            ORDER BY lr.display_name COLLATE NOCASE, lr.display_name;
            """);

        var rows = new List<LensRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new LensRow(
                reader.GetRequiredString("id"),
                reader.GetRequiredString("normalized_lens_key"),
                reader.GetRequiredString("display_name"),
                reader.GetRequiredString("deployment_status")));
        }

        var lenses = new List<LensRecord>();
        foreach (var row in rows)
        {
            var lifecycleStatus = LoadLatestLifecycleStatus(connection, row.Id);
            if (lifecycleStatus is null)
            {
                continue;
            }

            lenses.Add(new LensRecord(
                row.Id,
                row.NormalizedLensKey,
                row.DisplayName,
                LoadLinkedFiles(connection, row.Id),
                LoadLensReferences(connection, row.Id),
                lifecycleStatus,
                Enum.Parse<DeploymentStatus>(row.DeploymentStatus)));
        }

        return lenses;
    }

    private static IReadOnlyList<LensFile> GetUniqueScannedFiles(StagingFolderScanResult result)
    {
        return result.Lenses
            .SelectMany(lens => lens.Files)
            .Concat(result.UnassignedPatentFiles)
            .Concat(result.UnknownFiles)
            .GroupBy(file => StorePath.Normalize(file.AbsolutePath), StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(file => file.AbsolutePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(file => file.AbsolutePath, StringComparer.Ordinal)
            .ToList();
    }

    private static IReadOnlyList<LensFile> GetUniqueFiles(IEnumerable<LensFile> files)
    {
        return files
            .GroupBy(file => StorePath.Normalize(file.AbsolutePath), StringComparer.Ordinal)
            .Select(group => group.First())
            .ToList();
    }

    private static string PersistScannedFile(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string rootPath,
        string normalizedRootPath,
        LensFile file,
        DateTimeOffset scannedAt)
    {
        var normalizedPath = StorePath.Normalize(file.AbsolutePath);
        var fileId = FindFileIdByPath(connection, transaction, normalizedRootPath, normalizedPath, activeOnly: true)
            ?? FindFileIdByPath(connection, transaction, normalizedRootPath, normalizedPath, activeOnly: false)
            ?? FindFileIdByFingerprint(connection, transaction, normalizedRootPath, file);

        if (fileId is null)
        {
            fileId = $"file:{Guid.NewGuid():N}";
            InsertFile(connection, transaction, fileId, rootPath, normalizedRootPath, file, scannedAt);
        }
        else
        {
            UpdateFile(connection, transaction, fileId, rootPath, normalizedRootPath, file, scannedAt);
        }

        UpsertFilePath(connection, transaction, fileId, file, normalizedPath, scannedAt);
        ReplaceFileReferences(connection, transaction, fileId, file, scannedAt);

        return fileId;
    }

    private static string? FindFileIdByPath(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string normalizedRootPath,
        string normalizedPath,
        bool activeOnly)
    {
        using var command = connection.CreateCommand(
            """
            SELECT DISTINCT lf.id
            FROM lens_files lf
            INNER JOIN lens_file_paths lfp ON lfp.file_id = lf.id
            WHERE lf.normalized_root_path = $normalizedRootPath
                AND lfp.normalized_path = $normalizedPath
                AND ($activeOnly = 0 OR lfp.is_active = 1);
            """,
            transaction);
        command.AddParameter("$normalizedRootPath", normalizedRootPath);
        command.AddParameter("$normalizedPath", normalizedPath);
        command.AddParameter("$activeOnly", activeOnly ? 1 : 0);

        var ids = ReadStringColumn(command, "id");
        return ids.Count == 1 ? ids[0] : null;
    }

    private static string? FindFileIdByFingerprint(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string normalizedRootPath,
        LensFile file)
    {
        using var command = connection.CreateCommand(
            """
            SELECT id
            FROM lens_files
            WHERE normalized_root_path = $normalizedRootPath
                AND role = $role
                AND size_bytes = $sizeBytes
                AND last_modified_at = $lastModifiedAt
                AND sha256_hash = $sha256Hash;
            """,
            transaction);
        command.AddParameter("$normalizedRootPath", normalizedRootPath);
        command.AddParameter("$role", file.Role.ToString());
        command.AddParameter("$sizeBytes", file.Fingerprint.SizeInBytes);
        command.AddParameter("$lastModifiedAt", StoreDateTime.Format(file.Fingerprint.LastModifiedAt));
        command.AddParameter("$sha256Hash", file.Fingerprint.Sha256Hash);

        var ids = ReadStringColumn(command, "id");
        return ids.Count == 1 ? ids[0] : null;
    }

    private static void InsertFile(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string fileId,
        string rootPath,
        string normalizedRootPath,
        LensFile file,
        DateTimeOffset scannedAt)
    {
        using var command = connection.CreateCommand(
            """
            INSERT INTO lens_files (
                id,
                root_path,
                normalized_root_path,
                role,
                file_name,
                lens_key_candidate,
                size_bytes,
                last_modified_at,
                sha256_hash,
                fingerprint_scanned_at,
                first_seen_at,
                last_seen_at,
                missing_at,
                classification_confidence
            )
            VALUES (
                $id,
                $rootPath,
                $normalizedRootPath,
                $role,
                $fileName,
                $lensKeyCandidate,
                $sizeBytes,
                $lastModifiedAt,
                $sha256Hash,
                $fingerprintScannedAt,
                $firstSeenAt,
                $lastSeenAt,
                NULL,
                1.0
            );
            """,
            transaction);
        AddFileParameters(command, fileId, rootPath, normalizedRootPath, file, scannedAt);
        command.ExecuteNonQuery();
    }

    private static void UpdateFile(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string fileId,
        string rootPath,
        string normalizedRootPath,
        LensFile file,
        DateTimeOffset scannedAt)
    {
        using var command = connection.CreateCommand(
            """
            UPDATE lens_files
            SET
                root_path = $rootPath,
                normalized_root_path = $normalizedRootPath,
                role = $role,
                file_name = $fileName,
                lens_key_candidate = $lensKeyCandidate,
                size_bytes = $sizeBytes,
                last_modified_at = $lastModifiedAt,
                sha256_hash = $sha256Hash,
                fingerprint_scanned_at = $fingerprintScannedAt,
                last_seen_at = $lastSeenAt,
                missing_at = NULL
            WHERE id = $id;
            """,
            transaction);
        AddFileParameters(command, fileId, rootPath, normalizedRootPath, file, scannedAt);
        command.ExecuteNonQuery();
    }

    private static void AddFileParameters(
        SqliteCommand command,
        string fileId,
        string rootPath,
        string normalizedRootPath,
        LensFile file,
        DateTimeOffset scannedAt)
    {
        command.AddParameter("$id", fileId);
        command.AddParameter("$rootPath", rootPath);
        command.AddParameter("$normalizedRootPath", normalizedRootPath);
        command.AddParameter("$role", file.Role.ToString());
        command.AddParameter("$fileName", file.FileName);
        command.AddParameter("$lensKeyCandidate", file.LensKeyCandidate);
        command.AddParameter("$sizeBytes", file.Fingerprint.SizeInBytes);
        command.AddParameter("$lastModifiedAt", StoreDateTime.Format(file.Fingerprint.LastModifiedAt));
        command.AddParameter("$sha256Hash", file.Fingerprint.Sha256Hash);
        command.AddParameter("$fingerprintScannedAt", StoreDateTime.Format(file.Fingerprint.ScannedAt));
        command.AddParameter("$firstSeenAt", StoreDateTime.Format(scannedAt));
        command.AddParameter("$lastSeenAt", StoreDateTime.Format(scannedAt));
    }

    private static void UpsertFilePath(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string fileId,
        LensFile file,
        string normalizedPath,
        DateTimeOffset scannedAt)
    {
        using (var deactivateOtherPathsCommand = connection.CreateCommand(
            """
            UPDATE lens_file_paths
            SET
                is_active = 0,
                missing_at = COALESCE(missing_at, $missingAt)
            WHERE file_id = $fileId
                AND is_active = 1
                AND normalized_path <> $normalizedPath;
            """,
            transaction))
        {
            deactivateOtherPathsCommand.AddParameter("$fileId", fileId);
            deactivateOtherPathsCommand.AddParameter("$normalizedPath", normalizedPath);
            deactivateOtherPathsCommand.AddParameter("$missingAt", StoreDateTime.Format(scannedAt));
            deactivateOtherPathsCommand.ExecuteNonQuery();
        }

        using var command = connection.CreateCommand(
            """
            INSERT INTO lens_file_paths (
                file_id,
                absolute_path,
                normalized_path,
                file_name,
                first_seen_at,
                last_seen_at,
                missing_at,
                is_active
            )
            VALUES (
                $fileId,
                $absolutePath,
                $normalizedPath,
                $fileName,
                $firstSeenAt,
                $lastSeenAt,
                NULL,
                1
            )
            ON CONFLICT(file_id, normalized_path) DO UPDATE SET
                absolute_path = excluded.absolute_path,
                file_name = excluded.file_name,
                last_seen_at = excluded.last_seen_at,
                missing_at = NULL,
                is_active = 1;
            """,
            transaction);
        command.AddParameter("$fileId", fileId);
        command.AddParameter("$absolutePath", file.AbsolutePath);
        command.AddParameter("$normalizedPath", normalizedPath);
        command.AddParameter("$fileName", file.FileName);
        command.AddParameter("$firstSeenAt", StoreDateTime.Format(scannedAt));
        command.AddParameter("$lastSeenAt", StoreDateTime.Format(scannedAt));
        command.ExecuteNonQuery();
    }

    private static void MarkMissingFilesNotSeen(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string normalizedRootPath,
        IReadOnlySet<string> seenNormalizedPaths,
        DateTimeOffset scannedAt)
    {
        using var queryCommand = connection.CreateCommand(
            """
            SELECT
                lfp.id,
                lfp.file_id,
                lfp.normalized_path
            FROM lens_file_paths lfp
            INNER JOIN lens_files lf ON lf.id = lfp.file_id
            WHERE lf.normalized_root_path = $normalizedRootPath
                AND lfp.is_active = 1;
            """,
            transaction);
        queryCommand.AddParameter("$normalizedRootPath", normalizedRootPath);

        var missingRows = new List<(long PathId, string FileId)>();
        using (var reader = queryCommand.ExecuteReader())
        {
            while (reader.Read())
            {
                var normalizedPath = reader.GetRequiredString("normalized_path");
                if (!seenNormalizedPaths.Contains(normalizedPath))
                {
                    missingRows.Add((reader.GetRequiredInt64("id"), reader.GetRequiredString("file_id")));
                }
            }
        }

        foreach (var row in missingRows)
        {
            using (var markPathMissingCommand = connection.CreateCommand(
                """
                UPDATE lens_file_paths
                SET
                    is_active = 0,
                    missing_at = COALESCE(missing_at, $missingAt)
                WHERE id = $pathId;
                """,
                transaction))
            {
                markPathMissingCommand.AddParameter("$pathId", row.PathId);
                markPathMissingCommand.AddParameter("$missingAt", StoreDateTime.Format(scannedAt));
                markPathMissingCommand.ExecuteNonQuery();
            }

            using var markFileMissingCommand = connection.CreateCommand(
                """
                UPDATE lens_files
                SET missing_at = COALESCE(missing_at, $missingAt)
                WHERE id = $fileId
                    AND NOT EXISTS (
                        SELECT 1
                        FROM lens_file_paths
                        WHERE file_id = $fileId
                            AND is_active = 1
                    );
                """,
                transaction);
            markFileMissingCommand.AddParameter("$fileId", row.FileId);
            markFileMissingCommand.AddParameter("$missingAt", StoreDateTime.Format(scannedAt));
            markFileMissingCommand.ExecuteNonQuery();
        }
    }

    private static void ReplaceFileReferences(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string fileId,
        LensFile file,
        DateTimeOffset scannedAt)
    {
        using (var deleteCommand = connection.CreateCommand(
            """
            DELETE FROM patent_references
            WHERE file_id = $fileId
                AND lens_id IS NULL;
            """,
            transaction))
        {
            deleteCommand.AddParameter("$fileId", fileId);
            deleteCommand.ExecuteNonQuery();
        }

        foreach (var reference in file.PatentReferences)
        {
            InsertPatentReference(connection, transaction, fileId: fileId, lensId: null, reference, scannedAt);
        }
    }

    private static void UpsertLens(
        SqliteConnection connection,
        SqliteTransaction transaction,
        LensRecord lens,
        DateTimeOffset scannedAt)
    {
        using var command = connection.CreateCommand(
            """
            INSERT INTO lens_records (
                id,
                normalized_lens_key,
                display_name,
                deployment_status,
                notes,
                first_seen_at,
                last_seen_at
            )
            VALUES (
                $id,
                $normalizedLensKey,
                $displayName,
                $deploymentStatus,
                NULL,
                $firstSeenAt,
                $lastSeenAt
            )
            ON CONFLICT(id) DO UPDATE SET
                normalized_lens_key = excluded.normalized_lens_key,
                display_name = excluded.display_name,
                deployment_status = excluded.deployment_status,
                last_seen_at = excluded.last_seen_at;
            """,
            transaction);
        command.AddParameter("$id", lens.Id);
        command.AddParameter("$normalizedLensKey", lens.NormalizedLensKey);
        command.AddParameter("$displayName", lens.DisplayName);
        command.AddParameter("$deploymentStatus", lens.DeploymentStatus.ToString());
        command.AddParameter("$firstSeenAt", StoreDateTime.Format(scannedAt));
        command.AddParameter("$lastSeenAt", StoreDateTime.Format(scannedAt));
        command.ExecuteNonQuery();
    }

    private static void ReplaceLensReferences(
        SqliteConnection connection,
        SqliteTransaction transaction,
        LensRecord lens,
        DateTimeOffset scannedAt)
    {
        using (var deleteCommand = connection.CreateCommand(
            """
            DELETE FROM patent_references
            WHERE lens_id = $lensId
                AND file_id IS NULL;
            """,
            transaction))
        {
            deleteCommand.AddParameter("$lensId", lens.Id);
            deleteCommand.ExecuteNonQuery();
        }

        foreach (var reference in lens.PatentReferences)
        {
            InsertPatentReference(connection, transaction, fileId: null, lensId: lens.Id, reference, scannedAt);
        }
    }

    private static void InsertPatentReference(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string? fileId,
        string? lensId,
        PatentReference reference,
        DateTimeOffset scannedAt)
    {
        using var command = connection.CreateCommand(
            """
            INSERT INTO patent_references (
                lens_id,
                file_id,
                raw_text,
                normalized_value,
                jurisdiction,
                kind_code,
                source_file,
                confidence,
                example_label,
                created_at
            )
            VALUES (
                $lensId,
                $fileId,
                $rawText,
                $normalizedValue,
                $jurisdiction,
                $kindCode,
                $sourceFile,
                $confidence,
                $exampleLabel,
                $createdAt
            );
            """,
            transaction);
        command.AddParameter("$lensId", lensId);
        command.AddParameter("$fileId", fileId);
        command.AddParameter("$rawText", reference.RawText);
        command.AddParameter("$normalizedValue", reference.NormalizedValue);
        command.AddParameter("$jurisdiction", reference.Jurisdiction);
        command.AddParameter("$kindCode", reference.KindCode);
        command.AddParameter("$sourceFile", reference.SourceFile);
        command.AddParameter("$confidence", reference.Confidence);
        command.AddParameter("$exampleLabel", reference.ExampleLabel);
        command.AddParameter("$createdAt", StoreDateTime.Format(scannedAt));
        command.ExecuteNonQuery();
    }

    private static void DeactivateInferredLinks(
        SqliteConnection connection,
        SqliteTransaction transaction,
        IReadOnlyCollection<string> lensIds,
        DateTimeOffset scannedAt)
    {
        foreach (var lensId in lensIds)
        {
            using var command = connection.CreateCommand(
                """
                UPDATE lens_file_links
                SET
                    is_active = 0,
                    updated_at = $updatedAt
                WHERE lens_id = $lensId
                    AND is_manual = 0;
                """,
                transaction);
            command.AddParameter("$lensId", lensId);
            command.AddParameter("$updatedAt", StoreDateTime.Format(scannedAt));
            command.ExecuteNonQuery();
        }
    }

    private static void UpsertInferredLink(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string lensId,
        string fileId,
        DateTimeOffset scannedAt)
    {
        using var command = connection.CreateCommand(
            """
            INSERT INTO lens_file_links (
                lens_id,
                file_id,
                link_type,
                confidence,
                is_manual,
                is_active,
                created_at,
                updated_at
            )
            VALUES (
                $lensId,
                $fileId,
                $linkType,
                1.0,
                0,
                1,
                $createdAt,
                $updatedAt
            )
            ON CONFLICT(lens_id, file_id, link_type, is_manual) DO UPDATE SET
                confidence = excluded.confidence,
                is_active = 1,
                updated_at = excluded.updated_at;
            """,
            transaction);
        command.AddParameter("$lensId", lensId);
        command.AddParameter("$fileId", fileId);
        command.AddParameter("$linkType", InferredLinkType);
        command.AddParameter("$createdAt", StoreDateTime.Format(scannedAt));
        command.AddParameter("$updatedAt", StoreDateTime.Format(scannedAt));
        command.ExecuteNonQuery();
    }

    private static void InsertLifecycleSnapshot(
        SqliteConnection connection,
        SqliteTransaction transaction,
        LensRecord lens,
        IReadOnlyDictionary<string, string> fileIdsByNormalizedPath,
        DateTimeOffset scannedAt)
    {
        var status = lens.LifecycleStatus;
        using var command = connection.CreateCommand(
            """
            INSERT INTO lifecycle_snapshots (
                lens_id,
                stage,
                health,
                next_action,
                file_count,
                warning_count,
                error_count,
                input_fingerprint,
                computed_at,
                saved_at
            )
            VALUES (
                $lensId,
                $stage,
                $health,
                $nextAction,
                $fileCount,
                $warningCount,
                $errorCount,
                $inputFingerprint,
                $computedAt,
                $savedAt
            );

            SELECT last_insert_rowid();
            """,
            transaction);
        command.AddParameter("$lensId", lens.Id);
        command.AddParameter("$stage", status.Stage.ToString());
        command.AddParameter("$health", status.Health.ToString());
        command.AddParameter("$nextAction", status.NextAction);
        command.AddParameter("$fileCount", lens.Files.Count);
        command.AddParameter("$warningCount", status.Messages.Count(message => message.Severity == ValidationSeverity.Warning));
        command.AddParameter("$errorCount", status.Messages.Count(message => message.Severity == ValidationSeverity.Error));
        command.AddParameter("$inputFingerprint", ComputeInputFingerprint(lens.Files));
        command.AddParameter("$computedAt", StoreDateTime.Format(status.ComputedAt));
        command.AddParameter("$savedAt", StoreDateTime.Format(scannedAt));
        var snapshotId = Convert.ToInt64(command.ExecuteScalar());

        foreach (var message in status.Messages)
        {
            InsertValidationMessage(connection, transaction, snapshotId, message, fileIdsByNormalizedPath);
        }
    }

    private static void InsertValidationMessage(
        SqliteConnection connection,
        SqliteTransaction transaction,
        long snapshotId,
        ValidationMessage message,
        IReadOnlyDictionary<string, string> fileIdsByNormalizedPath)
    {
        var fileId = message.FilePath is null
            ? null
            : fileIdsByNormalizedPath.GetValueOrDefault(StorePath.Normalize(message.FilePath));

        using var command = connection.CreateCommand(
            """
            INSERT INTO validation_messages (
                lifecycle_snapshot_id,
                file_id,
                severity,
                code,
                message,
                file_path,
                evidence_json
            )
            VALUES (
                $snapshotId,
                $fileId,
                $severity,
                $code,
                $message,
                $filePath,
                $evidenceJson
            );
            """,
            transaction);
        command.AddParameter("$snapshotId", snapshotId);
        command.AddParameter("$fileId", fileId);
        command.AddParameter("$severity", message.Severity.ToString());
        command.AddParameter("$code", message.Code);
        command.AddParameter("$message", message.Message);
        command.AddParameter("$filePath", message.FilePath);
        command.AddParameter("$evidenceJson", message.Evidence);
        command.ExecuteNonQuery();
    }

    private static IReadOnlyList<LensFile> LoadLinkedFiles(SqliteConnection connection, string lensId)
    {
        using var command = connection.CreateCommand(
            """
            SELECT
                lf.id,
                lf.role,
                lf.lens_key_candidate,
                lf.size_bytes,
                lf.last_modified_at,
                lf.sha256_hash,
                lf.fingerprint_scanned_at,
                lf.first_seen_at,
                lf.last_seen_at,
                lf.missing_at,
                lfp.absolute_path,
                lfp.file_name
            FROM lens_file_links lfl
            INNER JOIN lens_files lf ON lf.id = lfl.file_id
            INNER JOIN lens_file_paths lfp ON lfp.file_id = lf.id AND lfp.is_active = 1
            WHERE lfl.lens_id = $lensId
                AND lfl.is_active = 1
            ORDER BY
                CASE lf.role
                    WHEN 'PatentPdf' THEN 0
                    WHEN 'AnalysisMarkdown' THEN 1
                    WHEN 'TypeScriptData' THEN 2
                    ELSE 3
                END,
                lfp.file_name COLLATE NOCASE,
                lfp.file_name;
            """);
        command.AddParameter("$lensId", lensId);

        var rows = new List<LinkedFileRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new LinkedFileRow(
                reader.GetRequiredString("id"),
                reader.GetRequiredString("role"),
                reader.GetRequiredString("absolute_path"),
                reader.GetRequiredString("file_name"),
                reader.GetNullableString("lens_key_candidate"),
                reader.GetRequiredInt64("size_bytes"),
                reader.GetRequiredString("last_modified_at"),
                reader.GetRequiredString("sha256_hash"),
                reader.GetRequiredString("fingerprint_scanned_at"),
                StoreDateTime.Parse(reader.GetRequiredString("first_seen_at")),
                StoreDateTime.Parse(reader.GetRequiredString("last_seen_at")),
                ReadNullableDateTimeOffset(reader.GetNullableString("missing_at"))));
        }

        var files = new List<LensFile>();
        foreach (var row in rows)
        {
            var fingerprint = new FileFingerprint(
                row.SizeInBytes,
                StoreDateTime.Parse(row.LastModifiedAt),
                row.Sha256Hash,
                StoreDateTime.Parse(row.FingerprintScannedAt));

            files.Add(new LensFile(
                Enum.Parse<LensFileRole>(row.Role),
                row.AbsolutePath,
                row.FileName,
                fingerprint,
                row.LensKeyCandidate,
                LoadFileReferences(connection, row.FileId),
                row.FirstSeenAt,
                row.LastSeenAt,
                row.MissingAt));
        }

        return files;
    }

    private static LifecycleStatus? LoadLatestLifecycleStatus(SqliteConnection connection, string lensId)
    {
        using var command = connection.CreateCommand(
            """
            SELECT
                id,
                stage,
                health,
                next_action,
                computed_at
            FROM lifecycle_snapshots
            WHERE lens_id = $lensId
            ORDER BY id DESC
            LIMIT 1;
            """);
        command.AddParameter("$lensId", lensId);

        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            return null;
        }

        var snapshotId = reader.GetRequiredInt64("id");
        return new LifecycleStatus(
            Enum.Parse<LifecycleStage>(reader.GetRequiredString("stage")),
            Enum.Parse<LifecycleHealth>(reader.GetRequiredString("health")),
            LoadValidationMessages(connection, snapshotId),
            reader.GetRequiredString("next_action"),
            StoreDateTime.Parse(reader.GetRequiredString("computed_at")));
    }

    private static IReadOnlyList<ValidationMessage> LoadValidationMessages(SqliteConnection connection, long snapshotId)
    {
        using var command = connection.CreateCommand(
            """
            SELECT
                severity,
                code,
                message,
                file_path,
                evidence_json
            FROM validation_messages
            WHERE lifecycle_snapshot_id = $snapshotId
            ORDER BY id;
            """);
        command.AddParameter("$snapshotId", snapshotId);

        var messages = new List<ValidationMessage>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            messages.Add(new ValidationMessage(
                reader.GetRequiredString("code"),
                Enum.Parse<ValidationSeverity>(reader.GetRequiredString("severity")),
                reader.GetRequiredString("message"),
                reader.GetNullableString("file_path"),
                reader.GetNullableString("evidence_json")));
        }

        return messages;
    }

    private static IReadOnlyList<PatentReference> LoadLensReferences(SqliteConnection connection, string lensId)
    {
        using var command = connection.CreateCommand(
            """
            SELECT
                raw_text,
                normalized_value,
                jurisdiction,
                kind_code,
                source_file,
                confidence,
                example_label
            FROM patent_references
            WHERE lens_id = $lensId
                AND file_id IS NULL
            ORDER BY normalized_value, id;
            """);
        command.AddParameter("$lensId", lensId);

        return ReadPatentReferences(command);
    }

    private static IReadOnlyList<PatentReference> LoadFileReferences(SqliteConnection connection, string fileId)
    {
        using var command = connection.CreateCommand(
            """
            SELECT
                raw_text,
                normalized_value,
                jurisdiction,
                kind_code,
                source_file,
                confidence,
                example_label
            FROM patent_references
            WHERE file_id = $fileId
                AND lens_id IS NULL
            ORDER BY normalized_value, id;
            """);
        command.AddParameter("$fileId", fileId);

        return ReadPatentReferences(command);
    }

    private static IReadOnlyList<PatentReference> ReadPatentReferences(SqliteCommand command)
    {
        var references = new List<PatentReference>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            references.Add(new PatentReference(
                reader.GetRequiredString("raw_text"),
                reader.GetRequiredString("normalized_value"),
                reader.GetRequiredString("jurisdiction"),
                reader.GetNullableString("kind_code"),
                reader.GetRequiredString("source_file"),
                reader.GetRequiredDouble("confidence"),
                reader.GetNullableString("example_label")));
        }

        return references;
    }

    private static IReadOnlyList<string> ReadStringColumn(SqliteCommand command, string columnName)
    {
        var values = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            values.Add(reader.GetRequiredString(columnName));
        }

        return values;
    }

    private static DateTimeOffset? ReadNullableDateTimeOffset(string? value)
    {
        return value is null ? null : StoreDateTime.Parse(value);
    }

    private static string ComputeInputFingerprint(IEnumerable<LensFile> files)
    {
        var input = string.Join(
            '\n',
            files
                .OrderBy(file => file.AbsolutePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(file => file.AbsolutePath, StringComparer.Ordinal)
                .Select(file => string.Join(
                    '|',
                    file.Role,
                    StorePath.Normalize(file.AbsolutePath),
                    file.Fingerprint.SizeInBytes,
                    StoreDateTime.Format(file.Fingerprint.LastModifiedAt),
                    file.Fingerprint.Sha256Hash)));

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input))).ToLowerInvariant();
    }

    private sealed record LensRow(
        string Id,
        string NormalizedLensKey,
        string DisplayName,
        string DeploymentStatus);

    private sealed record LinkedFileRow(
        string FileId,
        string Role,
        string AbsolutePath,
        string FileName,
        string? LensKeyCandidate,
        long SizeInBytes,
        string LastModifiedAt,
        string Sha256Hash,
        string FingerprintScannedAt,
        DateTimeOffset FirstSeenAt,
        DateTimeOffset LastSeenAt,
        DateTimeOffset? MissingAt);
}
