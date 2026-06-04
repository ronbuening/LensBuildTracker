using FluentAssertions;
using LensTracker.Cli;
using LensTracker.Core.Domain;
using LensTracker.Store;

namespace LensTracker.Tests;

public class CliTests
{
    [Fact]
    public void ScanCommand_PrintsHumanDiagnosticsForWarningFixture()
    {
        using var stagingFolder = FixtureFolder.Create();
        stagingFolder.WriteText("SoloLens.analysis.md", "Analysis cites US20130148006A1.");
        using var storeFolder = FixtureFolder.Create();
        var databasePath = Path.Combine(storeFolder.RootPath, "tracker.db");

        var result = RunCli(["scan", stagingFolder.RootPath, "--db", databasePath]);

        result.ExitCode.Should().Be(CliExitCodes.Success);
        result.Error.Should().BeEmpty();
        result.Output.Should().Contain("Lens: SoloLens");
        result.Output.Should().Contain("Stage: AnalysisMarkdownPresent");
        result.Output.Should().Contain("Warnings: 1");
        result.Output.Should().Contain("Missing expected files: Patent PDF, TypeScript data");
        result.Output.Should().Contain("Next action: Review validation messages before continuing.");
    }

    [Fact]
    public void ScanCommand_PersistsLinkedFixtureToConfiguredDatabase()
    {
        using var stagingFolder = FixtureFolder.CopyFromProjectFixture("Linked");
        using var storeFolder = FixtureFolder.Create();
        var databasePath = Path.Combine(storeFolder.RootPath, "tracker.db");

        var result = RunCli(["scan", stagingFolder.RootPath, "--db", databasePath]);

        result.ExitCode.Should().Be(CliExitCodes.Success);
        result.Error.Should().BeEmpty();
        result.Output.Should().Contain("Lens: PanasonicG14mmf25II");
        result.Output.Should().Contain("Stage: TypeScriptDataPresent");
        result.Output.Should().Contain("Missing expected files: none");

        var repository = new LensRepository(new SqliteConnectionFactory(databasePath));
        var lens = repository.ListCurrentLenses().Should().ContainSingle().Subject;
        lens.NormalizedLensKey.Should().Be("panasonicg14mmf25ii");
        lens.Files.Select(file => file.Role).Should().BeEquivalentTo([
            LensFileRole.PatentPdf,
            LensFileRole.AnalysisMarkdown,
            LensFileRole.TypeScriptData,
        ]);
    }

    [Fact]
    public void ScanCommand_PrintsUnassignedPatentPdfSection()
    {
        using var stagingFolder = FixtureFolder.CopyFromProjectFixture("UnassignedPdf");
        using var storeFolder = FixtureFolder.Create();
        var databasePath = Path.Combine(storeFolder.RootPath, "tracker.db");

        var result = RunCli(["scan", stagingFolder.RootPath, "--db", databasePath]);

        result.ExitCode.Should().Be(CliExitCodes.Success);
        result.Error.Should().BeEmpty();
        result.Output.Should().Contain("No grouped lenses found.");
        result.Output.Should().Contain("Unassigned patent PDFs (1):");
        result.Output.Should().Contain("US7408719.pdf");
        result.Output.Should().Contain("References: US7408719");
    }

    [Fact]
    public void ScanCommand_PrintsPreviouslyTrackedMissingFiles()
    {
        using var stagingFolder = FixtureFolder.CopyFromProjectFixture("Linked");
        using var storeFolder = FixtureFolder.Create();
        var databasePath = Path.Combine(storeFolder.RootPath, "tracker.db");
        const string dataFileName = "Panasonic_G_14mm_f-2.5_II.data.ts";

        RunCli(["scan", stagingFolder.RootPath, "--db", databasePath])
            .ExitCode
            .Should()
            .Be(CliExitCodes.Success);

        File.Delete(Path.Combine(stagingFolder.RootPath, dataFileName));

        var result = RunCli(["scan", stagingFolder.RootPath, "--db", databasePath]);

        result.ExitCode.Should().Be(CliExitCodes.Success);
        result.Error.Should().BeEmpty();
        result.Output.Should().Contain("Previously tracked missing files (1):");
        result.Output.Should().Contain($"TypeScript data: {dataFileName}");
    }

    [Fact]
    public void ScanCommand_InvalidUsageReturnsUsageError()
    {
        var result = RunCli([]);

        result.ExitCode.Should().Be(CliExitCodes.InvalidUsage);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain("Missing command.");
        result.Error.Should().Contain("Usage:");
    }

    [Fact]
    public void ScanCommand_MissingFolderReturnsMissingFolderError()
    {
        using var storeFolder = FixtureFolder.Create();
        var missingFolder = Path.Combine(storeFolder.RootPath, "missing-staging");
        var databasePath = Path.Combine(storeFolder.RootPath, "tracker.db");

        var result = RunCli(["scan", missingFolder, "--db", databasePath]);

        result.ExitCode.Should().Be(CliExitCodes.StagingFolderMissing);
        result.Output.Should().BeEmpty();
        result.Error.Should().Contain("Staging folder does not exist:");
        result.Error.Should().Contain(missingFolder);
    }

    private static CliRunResult RunCli(string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var exitCode = new CliApplication(
            output,
            error,
            new DefaultDatabasePathResolver())
            .Run(args);

        return new CliRunResult(exitCode, output.ToString(), error.ToString());
    }

    private sealed record CliRunResult(int ExitCode, string Output, string Error);
}
