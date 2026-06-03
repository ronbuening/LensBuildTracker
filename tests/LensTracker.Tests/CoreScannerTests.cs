using FluentAssertions;
using LensTracker.Core.Domain;
using LensTracker.Core.Lifecycle;
using LensTracker.Core.Scanning;

namespace LensTracker.Tests;

public class CoreScannerTests
{
    [Theory]
    [InlineData("PanasonicG14mmf25II.analysis.md")]
    [InlineData("PanasonicG14mmf25II.data.ts")]
    [InlineData("Panasonic_G_14mm_f-2.5_II.data.ts")]
    [InlineData("panasonic-g-14mm-f2.5-ii.analysis.md")]
    [InlineData("Panasonic G 14 mm f/2.5 Mark II.analysis.md")]
    public void LensKeyNormalizer_NormalizesKnownLensNameVariants(string fileName)
    {
        LensKeyNormalizer.NormalizeFileName(fileName).Should().Be("panasonicg14mmf25ii");
    }

    [Fact]
    public void PatentReferenceExtractor_ExtractsSupportedPatentReferences()
    {
        var extractor = new PatentReferenceExtractor();
        const string text = "US20130148006A1 US7408719 JP2017167327A WO2021117563A1 EP1234567A2";

        var references = extractor.Extract(text, "fixture.txt");

        references.Select(reference => reference.NormalizedValue).Should().BeEquivalentTo(
            "US20130148006A1",
            "US7408719",
            "JP2017167327A",
            "WO2021117563A1",
            "EP1234567A2");
    }

    [Fact]
    public void Scanner_GroupsAnalysisAndDataByNormalizedKeyAndLinksPdfByPatentReference()
    {
        using var fixture = FixtureFolder.CopyFromProjectFixture("Linked");
        fixture.SetLastWriteTimeUtc("PanasonicG14mmf25II.analysis.md", new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero));
        fixture.SetLastWriteTimeUtc("Panasonic_G_14mm_f-2.5_II.data.ts", new DateTimeOffset(2024, 1, 3, 0, 0, 0, TimeSpan.Zero));
        fixture.SetLastWriteTimeUtc("US20130148006A1.pdf", new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var result = new StagingFolderScanner().Scan(fixture.RootPath);

        result.Lenses.Should().ContainSingle();
        result.UnassignedPatentFiles.Should().BeEmpty();
        var lens = result.Lenses.Single();
        lens.NormalizedLensKey.Should().Be("panasonicg14mmf25ii");
        lens.Files.Select(file => file.Role).Should().BeEquivalentTo([
            LensFileRole.PatentPdf,
            LensFileRole.AnalysisMarkdown,
            LensFileRole.TypeScriptData,
        ]);
        lens.PatentReferences.Select(reference => reference.NormalizedValue).Should().Contain("US20130148006A1");
        lens.LifecycleStatus.Stage.Should().Be(LifecycleStage.TypeScriptDataPresent);
        lens.LifecycleStatus.Health.Should().Be(LifecycleHealth.Clean);
    }

    [Fact]
    public void Scanner_LeavesStandalonePdfUnassigned()
    {
        using var fixture = FixtureFolder.CopyFromProjectFixture("UnassignedPdf");

        var result = new StagingFolderScanner().Scan(fixture.RootPath);

        result.Lenses.Should().BeEmpty();
        result.UnassignedPatentFiles.Should().ContainSingle();
        result.UnassignedPatentFiles.Single().PatentReferences.Single().NormalizedValue.Should().Be("US7408719");
    }

    [Fact]
    public void Scanner_ReportsAnalysisOnlyStageAndMissingPdfWarning()
    {
        using var fixture = FixtureFolder.Create();
        fixture.WriteText("SoloLens.analysis.md", "Analysis cites US20130148006A1.");

        var result = new StagingFolderScanner().Scan(fixture.RootPath);

        var lens = result.Lenses.Should().ContainSingle().Subject;
        lens.LifecycleStatus.Stage.Should().Be(LifecycleStage.AnalysisMarkdownPresent);
        lens.LifecycleStatus.Health.Should().Be(LifecycleHealth.Warning);
        lens.LifecycleStatus.Messages.Select(message => message.Code).Should().Contain("missing-linked-patent-pdf");
    }

    [Fact]
    public void Scanner_ReportsAnalysisVerifiedAgainstPatentWhenPdfIsLinked()
    {
        using var fixture = FixtureFolder.Create();
        fixture.WriteText("VerifiedLens.analysis.md", "Analysis cites US20130148006A1.");
        fixture.WriteText("US20130148006A1.pdf", "fixture pdf placeholder");

        var result = new StagingFolderScanner().Scan(fixture.RootPath);

        var lens = result.Lenses.Should().ContainSingle().Subject;
        lens.LifecycleStatus.Stage.Should().Be(LifecycleStage.AnalysisVerifiedAgainstPatent);
        lens.LifecycleStatus.Health.Should().Be(LifecycleHealth.Clean);
    }

    [Fact]
    public void LifecycleInferrer_ReportsPdfOnlyStageForExplicitlyLinkedPdf()
    {
        var pdfFile = CreateLensFile(
            LensFileRole.PatentPdf,
            "US7408719.pdf",
            ["US7408719"],
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var status = new LifecycleInferrer().Infer([pdfFile], computedAt: DateTimeOffset.UnixEpoch);

        status.Stage.Should().Be(LifecycleStage.PatentPdfPresent);
        status.Health.Should().Be(LifecycleHealth.Clean);
    }

    [Fact]
    public void LifecycleInferrer_WarnsWhenLinkedFilesCiteDifferentPatentReferences()
    {
        var analysisFile = CreateLensFile(
            LensFileRole.AnalysisMarkdown,
            "Mismatch.analysis.md",
            ["US20130148006A1"],
            new DateTimeOffset(2024, 1, 2, 0, 0, 0, TimeSpan.Zero));
        var pdfFile = CreateLensFile(
            LensFileRole.PatentPdf,
            "US7408719.pdf",
            ["US7408719"],
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));

        var status = new LifecycleInferrer().Infer([analysisFile, pdfFile], computedAt: DateTimeOffset.UnixEpoch);

        status.Stage.Should().Be(LifecycleStage.AnalysisMarkdownPresent);
        status.Health.Should().Be(LifecycleHealth.Warning);
        status.Messages.Select(message => message.Code).Should().Contain("mismatched-patent-reference");
    }

    [Fact]
    public void Scanner_WarnsForDuplicateCandidatesCaseCollisionsAmbiguousPdfsAndStaleData()
    {
        using var fixture = FixtureFolder.Create();
        fixture.WriteText(Path.Combine("A", "CaseLens.analysis.md"), "Analysis cites US20130148006A1.");
        fixture.WriteText(Path.Combine("B", "caselens.analysis.md"), "Second analysis cites US20130148006A1.");
        fixture.WriteText("CaseLens.data.ts", "export const patent = 'US20130148006A1';");
        fixture.WriteText("US20130148006A1.pdf", "fixture pdf placeholder");
        fixture.WriteText("US-2013-0148006-A1.pdf", "fixture pdf placeholder");
        fixture.SetLastWriteTimeUtc(Path.Combine("A", "CaseLens.analysis.md"), new DateTimeOffset(2024, 2, 2, 0, 0, 0, TimeSpan.Zero));
        fixture.SetLastWriteTimeUtc(Path.Combine("B", "caselens.analysis.md"), new DateTimeOffset(2024, 2, 3, 0, 0, 0, TimeSpan.Zero));
        fixture.SetLastWriteTimeUtc("CaseLens.data.ts", new DateTimeOffset(2024, 2, 1, 0, 0, 0, TimeSpan.Zero));

        var result = new StagingFolderScanner().Scan(fixture.RootPath);

        var lens = result.Lenses.Should().ContainSingle().Subject;
        lens.LifecycleStatus.Health.Should().Be(LifecycleHealth.Warning);
        lens.LifecycleStatus.Messages.Select(message => message.Code).Should().Contain([
            "duplicate-analysis-markdown-candidate",
            "case-collision",
            "ambiguous-pdf-match",
            "data-older-than-analysis",
        ]);
    }

    [Fact]
    public void Scanner_WarnsWhenAnalysisAndDataCiteDifferentPatentReferences()
    {
        using var fixture = FixtureFolder.Create();
        fixture.WriteText("MismatchLens.analysis.md", "Analysis cites US20130148006A1.");
        fixture.WriteText("MismatchLens.data.ts", "export const patent = 'US7408719';");
        fixture.WriteText("US20130148006A1.pdf", "fixture pdf placeholder");

        var result = new StagingFolderScanner().Scan(fixture.RootPath);

        var lens = result.Lenses.Should().ContainSingle().Subject;
        lens.LifecycleStatus.Stage.Should().Be(LifecycleStage.TypeScriptDataPresent);
        lens.LifecycleStatus.Health.Should().Be(LifecycleHealth.Warning);
        lens.LifecycleStatus.Messages.Select(message => message.Code).Should().Contain("mismatched-data-patent-reference");
    }

    private static LensFile CreateLensFile(
        LensFileRole role,
        string fileName,
        IReadOnlyList<string> patentReferenceValues,
        DateTimeOffset lastModifiedAt)
    {
        var absolutePath = Path.Combine(Path.GetTempPath(), fileName);
        var references = patentReferenceValues
            .Select(value => new PatentReference(value, value, value[..2], null, absolutePath, 1.0))
            .ToList();

        return new LensFile(
            role,
            absolutePath,
            fileName,
            new FileFingerprint(1, lastModifiedAt, new string('0', 64), DateTimeOffset.UnixEpoch),
            role is LensFileRole.AnalysisMarkdown or LensFileRole.TypeScriptData
                ? LensKeyNormalizer.NormalizeFileName(fileName)
                : null,
            references);
    }
}
