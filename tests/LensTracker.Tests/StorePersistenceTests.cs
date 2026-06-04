using FluentAssertions;
using LensTracker.Core.Domain;
using LensTracker.Core.Scanning;
using LensTracker.Store;

namespace LensTracker.Tests;

public class StorePersistenceTests
{
    [Fact]
    public void MigrationRunner_CreatesSchemaAndIsIdempotent()
    {
        using var storeFolder = FixtureFolder.Create();
        var factory = CreateMigratedFactory(storeFolder);

        new MigrationRunner(factory).ApplyMigrations();

        CountRows(factory, "schema_migrations").Should().Be(1);
        TableExists(factory, "settings").Should().BeTrue();
        TableExists(factory, "lens_records").Should().BeTrue();
        TableExists(factory, "lens_files").Should().BeTrue();
        TableExists(factory, "lens_file_paths").Should().BeTrue();
        TableExists(factory, "lens_file_links").Should().BeTrue();
        TableExists(factory, "patent_references").Should().BeTrue();
        TableExists(factory, "lifecycle_snapshots").Should().BeTrue();
        TableExists(factory, "validation_messages").Should().BeTrue();
    }

    [Fact]
    public void SaveScanResult_PersistsAndReloadsLinkedFixture()
    {
        using var stagingFolder = FixtureFolder.CopyFromProjectFixture("Linked");
        SetLinkedFixtureTimes(stagingFolder);
        using var storeFolder = FixtureFolder.Create();
        var factory = CreateMigratedFactory(storeFolder);
        var repository = new LensRepository(factory);

        repository.SaveScanResult(new StagingFolderScanner().Scan(stagingFolder.RootPath));

        var lenses = repository.ListCurrentLenses();
        var lens = lenses.Should().ContainSingle().Subject;
        lens.Id.Should().Be("lens:panasonicg14mmf25ii");
        lens.NormalizedLensKey.Should().Be("panasonicg14mmf25ii");
        lens.Files.Select(file => file.Role).Should().BeEquivalentTo([
            LensFileRole.PatentPdf,
            LensFileRole.AnalysisMarkdown,
            LensFileRole.TypeScriptData,
        ]);
        lens.Files.Should().OnlyContain(file => file.FirstSeenAt.HasValue && file.LastSeenAt.HasValue && file.MissingAt == null);
        lens.PatentReferences.Select(reference => reference.NormalizedValue).Should().Contain("US20130148006A1");
        lens.LifecycleStatus.Stage.Should().Be(LifecycleStage.TypeScriptDataPresent);
        lens.LifecycleStatus.Health.Should().Be(LifecycleHealth.Clean);
        lens.LifecycleStatus.Messages.Should().BeEmpty();

        CountRows(factory, "lens_records").Should().Be(1);
        CountRows(factory, "lens_files").Should().Be(3);
        CountRows(factory, "lifecycle_snapshots").Should().Be(1);
        CountRows(factory, "validation_messages").Should().Be(0);
        CountRows(factory, "patent_references").Should().BeGreaterThan(0);
    }

    [Fact]
    public void SaveScanResult_PersistsAndReloadsValidationMessages()
    {
        using var stagingFolder = FixtureFolder.Create();
        stagingFolder.WriteText("SoloLens.analysis.md", "Analysis cites US20130148006A1.");
        using var storeFolder = FixtureFolder.Create();
        var factory = CreateMigratedFactory(storeFolder);
        var repository = new LensRepository(factory);

        repository.SaveScanResult(new StagingFolderScanner().Scan(stagingFolder.RootPath));

        var lens = repository.ListCurrentLenses().Should().ContainSingle().Subject;
        lens.LifecycleStatus.Health.Should().Be(LifecycleHealth.Warning);
        lens.LifecycleStatus.Messages.Select(message => message.Code).Should().Contain("missing-linked-patent-pdf");
        CountRows(factory, "validation_messages").Should().Be(1);
    }

    [Fact]
    public void SaveScanResult_PreservesFileIdentitiesAndAppendsLifecycleSnapshotsAcrossRepeatedScans()
    {
        using var stagingFolder = FixtureFolder.CopyFromProjectFixture("Linked");
        SetLinkedFixtureTimes(stagingFolder);
        using var storeFolder = FixtureFolder.Create();
        var factory = CreateMigratedFactory(storeFolder);
        var lensRepository = new LensRepository(factory);
        var fileRepository = new FileRepository(factory);
        var scanner = new StagingFolderScanner();

        lensRepository.SaveScanResult(scanner.Scan(stagingFolder.RootPath));
        var firstFiles = fileRepository
            .ListTrackedFiles(stagingFolder.RootPath)
            .ToDictionary(file => file.NormalizedPath);

        lensRepository.SaveScanResult(scanner.Scan(stagingFolder.RootPath));
        var secondFiles = fileRepository
            .ListTrackedFiles(stagingFolder.RootPath)
            .ToDictionary(file => file.NormalizedPath);

        secondFiles.Keys.Should().BeEquivalentTo(firstFiles.Keys);
        foreach (var path in firstFiles.Keys)
        {
            secondFiles[path].FileId.Should().Be(firstFiles[path].FileId);
            secondFiles[path].FirstSeenAt.Should().Be(firstFiles[path].FirstSeenAt);
            secondFiles[path].LastSeenAt.Should().BeOnOrAfter(firstFiles[path].LastSeenAt);
            secondFiles[path].MissingAt.Should().BeNull();
            secondFiles[path].IsActive.Should().BeTrue();
        }

        CountRows(factory, "lifecycle_snapshots").Should().Be(2);
    }

    [Fact]
    public void SaveScanResult_MarksTrackedFilesMissingWithoutDeletingHistory()
    {
        using var stagingFolder = FixtureFolder.CopyFromProjectFixture("Linked");
        SetLinkedFixtureTimes(stagingFolder);
        using var storeFolder = FixtureFolder.Create();
        var factory = CreateMigratedFactory(storeFolder);
        var lensRepository = new LensRepository(factory);
        var fileRepository = new FileRepository(factory);
        var scanner = new StagingFolderScanner();
        const string dataFileName = "Panasonic_G_14mm_f-2.5_II.data.ts";

        lensRepository.SaveScanResult(scanner.Scan(stagingFolder.RootPath));
        File.Delete(Path.Combine(stagingFolder.RootPath, dataFileName));
        lensRepository.SaveScanResult(scanner.Scan(stagingFolder.RootPath));

        var allTrackedFiles = fileRepository.ListTrackedFiles(stagingFolder.RootPath, includeMissing: true);
        var missingDataFile = allTrackedFiles.Single(file => file.FileName == dataFileName);
        missingDataFile.IsActive.Should().BeFalse();
        missingDataFile.MissingAt.Should().NotBeNull();

        fileRepository
            .ListTrackedFiles(stagingFolder.RootPath)
            .Select(file => file.FileName)
            .Should()
            .NotContain(dataFileName);
    }

    [Fact]
    public void SaveScanResult_PreservesLogicalFileIdentityWhenAFileIsRenamed()
    {
        using var stagingFolder = FixtureFolder.CopyFromProjectFixture("Linked");
        SetLinkedFixtureTimes(stagingFolder);
        using var storeFolder = FixtureFolder.Create();
        var factory = CreateMigratedFactory(storeFolder);
        var lensRepository = new LensRepository(factory);
        var fileRepository = new FileRepository(factory);
        var scanner = new StagingFolderScanner();
        var oldPath = Path.Combine(stagingFolder.RootPath, "Panasonic_G_14mm_f-2.5_II.data.ts");
        var newPath = Path.Combine(stagingFolder.RootPath, "Panasonic-G-14mm-f2.5-II.data.ts");

        lensRepository.SaveScanResult(scanner.Scan(stagingFolder.RootPath));
        File.Move(oldPath, newPath);
        lensRepository.SaveScanResult(scanner.Scan(stagingFolder.RootPath));

        var allTrackedFiles = fileRepository.ListTrackedFiles(stagingFolder.RootPath, includeMissing: true);
        var oldPathRow = allTrackedFiles.Single(file => file.AbsolutePath == oldPath);
        var newPathRow = allTrackedFiles.Single(file => file.AbsolutePath == newPath);

        oldPathRow.FileId.Should().Be(newPathRow.FileId);
        oldPathRow.IsActive.Should().BeFalse();
        oldPathRow.MissingAt.Should().NotBeNull();
        newPathRow.IsActive.Should().BeTrue();
        newPathRow.MissingAt.Should().BeNull();
    }

    [Fact]
    public void SettingsRepository_RoundTripsJsonSettings()
    {
        using var storeFolder = FixtureFolder.Create();
        var factory = CreateMigratedFactory(storeFolder);
        var repository = new SettingsRepository(factory);
        var settings = new FolderSettings(
            "/tmp/staging",
            ["/tmp/staging", "/tmp/other-staging"]);

        repository.Set("last-selected-folders", settings);

        repository.Get<FolderSettings>("last-selected-folders").Should().BeEquivalentTo(settings);
        repository.Get<FolderSettings>("missing-key").Should().BeNull();
    }

    private static SqliteConnectionFactory CreateMigratedFactory(FixtureFolder storeFolder)
    {
        var factory = new SqliteConnectionFactory(Path.Combine(storeFolder.RootPath, "tracker.db"));
        new MigrationRunner(factory).ApplyMigrations();
        return factory;
    }

    private static void SetLinkedFixtureTimes(FixtureFolder fixture)
    {
        fixture.SetLastWriteTimeUtc("PanasonicG14mmf25II.analysis.md", new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero));
        fixture.SetLastWriteTimeUtc("Panasonic_G_14mm_f-2.5_II.data.ts", new DateTimeOffset(2024, 1, 3, 0, 0, 0, TimeSpan.Zero));
        fixture.SetLastWriteTimeUtc("US20130148006A1.pdf", new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }

    private static long CountRows(SqliteConnectionFactory factory, string tableName)
    {
        using var connection = factory.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static bool TableExists(SqliteConnectionFactory factory, string tableName)
    {
        using var connection = factory.OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $tableName;";
        command.Parameters.AddWithValue("$tableName", tableName);
        return Convert.ToInt64(command.ExecuteScalar()) > 0;
    }

    private sealed record FolderSettings(string LastSelectedFolder, string[] RecentFolders);
}
