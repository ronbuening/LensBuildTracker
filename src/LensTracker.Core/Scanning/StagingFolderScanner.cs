using System.Security.Cryptography;
using LensTracker.Core.Domain;
using LensTracker.Core.Lifecycle;

namespace LensTracker.Core.Scanning;

public sealed class StagingFolderScanner
{
    private readonly LifecycleInferrer lifecycleInferrer;
    private readonly PatentReferenceExtractor patentReferenceExtractor;

    public StagingFolderScanner()
        : this(new PatentReferenceExtractor(), new LifecycleInferrer())
    {
    }

    public StagingFolderScanner(
        PatentReferenceExtractor patentReferenceExtractor,
        LifecycleInferrer lifecycleInferrer)
    {
        this.patentReferenceExtractor = patentReferenceExtractor;
        this.lifecycleInferrer = lifecycleInferrer;
    }

    public StagingFolderScanResult Scan(string rootPath)
    {
        if (!Directory.Exists(rootPath))
        {
            throw new DirectoryNotFoundException($"Staging folder does not exist: {rootPath}");
        }

        var scannedAt = DateTimeOffset.UtcNow;
        var allFiles = Directory
            .EnumerateFiles(rootPath, "*", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ThenBy(path => path, StringComparer.Ordinal)
            .Select(path => CreateLensFile(path, scannedAt))
            .ToList();

        var knownLensFiles = allFiles
            .Where(file => file.Role is LensFileRole.AnalysisMarkdown or LensFileRole.TypeScriptData)
            .ToList();
        var patentPdfFiles = allFiles
            .Where(file => file.Role == LensFileRole.PatentPdf)
            .ToList();
        var unknownFiles = allFiles
            .Where(file => file.Role == LensFileRole.Unknown)
            .ToList();

        var lenses = BuildLensRecords(knownLensFiles, patentPdfFiles, scannedAt);
        var linkedPdfPaths = lenses
            .SelectMany(lens => lens.Files)
            .Where(file => file.Role == LensFileRole.PatentPdf)
            .Select(file => file.AbsolutePath)
            .ToHashSet(StringComparer.Ordinal);

        var unassignedPatentFiles = patentPdfFiles
            .Where(file => !linkedPdfPaths.Contains(file.AbsolutePath))
            .OrderBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(file => file.FileName, StringComparer.Ordinal)
            .ToList();

        return new StagingFolderScanResult(
            Path.GetFullPath(rootPath),
            lenses,
            unassignedPatentFiles,
            unknownFiles,
            scannedAt);
    }

    private List<LensRecord> BuildLensRecords(
        IReadOnlyCollection<LensFile> knownLensFiles,
        IReadOnlyCollection<LensFile> patentPdfFiles,
        DateTimeOffset scannedAt)
    {
        return knownLensFiles
            .Where(file => !string.IsNullOrWhiteSpace(file.LensKeyCandidate))
            .GroupBy(file => file.LensKeyCandidate!, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => BuildLensRecord(group.Key, group.ToList(), patentPdfFiles, scannedAt))
            .ToList();
    }

    private LensRecord BuildLensRecord(
        string normalizedLensKey,
        IReadOnlyCollection<LensFile> groupedFiles,
        IReadOnlyCollection<LensFile> patentPdfFiles,
        DateTimeOffset scannedAt)
    {
        var messages = BuildGroupMessages(groupedFiles);
        var groupedReferenceValues = groupedFiles
            .SelectMany(file => file.PatentReferences)
            .Select(reference => reference.NormalizedValue)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var matchedPdfs = groupedReferenceValues.Count == 0
            ? []
            : patentPdfFiles
                .Where(pdf => pdf.PatentReferences.Any(reference => groupedReferenceValues.Contains(reference.NormalizedValue)))
                .OrderBy(pdf => pdf.FileName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(pdf => pdf.FileName, StringComparer.Ordinal)
                .ToList();

        if (matchedPdfs.Count > 1)
        {
            messages.Add(new ValidationMessage(
                "ambiguous-pdf-match",
                ValidationSeverity.Warning,
                "Multiple patent PDFs match this lens candidate.",
                null,
                string.Join(", ", matchedPdfs.Select(pdf => pdf.FileName))));
        }

        var linkedFiles = groupedFiles
            .Concat(matchedPdfs)
            .OrderBy(file => GetRoleSortOrder(file.Role))
            .ThenBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(file => file.FileName, StringComparer.Ordinal)
            .ToList();

        var lifecycleStatus = lifecycleInferrer.Infer(linkedFiles, messages, scannedAt);

        return new LensRecord(
            $"lens:{normalizedLensKey}",
            normalizedLensKey,
            GetDisplayName(groupedFiles),
            linkedFiles,
            CollectReferences(linkedFiles),
            lifecycleStatus,
            DeploymentStatus.Unknown);
    }

    private LensFile CreateLensFile(string path, DateTimeOffset scannedAt)
    {
        var role = FileClassifier.Classify(path);
        var fileName = Path.GetFileName(path);
        var absolutePath = Path.GetFullPath(path);
        var patentReferences = role switch
        {
            LensFileRole.PatentPdf => patentReferenceExtractor.Extract(fileName, absolutePath),
            LensFileRole.AnalysisMarkdown or LensFileRole.TypeScriptData => patentReferenceExtractor.Extract(File.ReadAllText(path), absolutePath),
            _ => [],
        };
        var lensKeyCandidate = role is LensFileRole.AnalysisMarkdown or LensFileRole.TypeScriptData
            ? LensKeyNormalizer.NormalizeFileName(fileName)
            : null;

        return new LensFile(
            role,
            absolutePath,
            fileName,
            CreateFingerprint(path, scannedAt),
            lensKeyCandidate,
            patentReferences);
    }

    private static FileFingerprint CreateFingerprint(string path, DateTimeOffset scannedAt)
    {
        var fileInfo = new FileInfo(path);
        using var fileStream = File.OpenRead(path);
        var hash = SHA256.HashData(fileStream);

        return new FileFingerprint(
            fileInfo.Length,
            new DateTimeOffset(fileInfo.LastWriteTimeUtc),
            Convert.ToHexString(hash).ToLowerInvariant(),
            scannedAt);
    }

    private static List<ValidationMessage> BuildGroupMessages(IReadOnlyCollection<LensFile> groupedFiles)
    {
        var messages = new List<ValidationMessage>();

        foreach (var roleGroup in groupedFiles.GroupBy(file => file.Role).Where(group => group.Count() > 1))
        {
            messages.Add(new ValidationMessage(
                $"duplicate-{GetRoleCode(roleGroup.Key)}-candidate",
                ValidationSeverity.Warning,
                $"Multiple {GetRoleLabel(roleGroup.Key)} files normalize to the same lens key.",
                roleGroup.First().AbsolutePath,
                string.Join(", ", roleGroup.Select(file => file.FileName).Order(StringComparer.OrdinalIgnoreCase))));
        }

        var candidates = groupedFiles
            .Select(file => LensKeyNormalizer.GetLensNameCandidate(file.FileName))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        var ignoreCaseCandidateCount = candidates.Distinct(StringComparer.OrdinalIgnoreCase).Count();
        if (candidates.Count != ignoreCaseCandidateCount)
        {
            messages.Add(new ValidationMessage(
                "case-collision",
                ValidationSeverity.Warning,
                "Multiple files differ only by case after lens name extraction.",
                groupedFiles.First().AbsolutePath,
                string.Join(", ", candidates.Order(StringComparer.OrdinalIgnoreCase))));
        }

        return messages;
    }

    private static IReadOnlyList<PatentReference> CollectReferences(IEnumerable<LensFile> files)
    {
        return files
            .SelectMany(file => file.PatentReferences)
            .GroupBy(reference => reference.NormalizedValue, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(reference => reference.NormalizedValue, StringComparer.Ordinal)
            .ToList();
    }

    private static string GetDisplayName(IEnumerable<LensFile> files)
    {
        var preferredFile = files
            .OrderBy(file => file.Role == LensFileRole.AnalysisMarkdown ? 0 : 1)
            .ThenBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .First();

        return LensKeyNormalizer.GetLensNameCandidate(preferredFile.FileName)
            .Replace('_', ' ')
            .Replace('-', ' ')
            .Trim();
    }

    private static int GetRoleSortOrder(LensFileRole role)
    {
        return role switch
        {
            LensFileRole.PatentPdf => 0,
            LensFileRole.AnalysisMarkdown => 1,
            LensFileRole.TypeScriptData => 2,
            _ => 3,
        };
    }

    private static string GetRoleCode(LensFileRole role)
    {
        return role switch
        {
            LensFileRole.AnalysisMarkdown => "analysis-markdown",
            LensFileRole.TypeScriptData => "typescript-data",
            LensFileRole.PatentPdf => "patent-pdf",
            _ => "unknown-file",
        };
    }

    private static string GetRoleLabel(LensFileRole role)
    {
        return role switch
        {
            LensFileRole.AnalysisMarkdown => "analysis Markdown",
            LensFileRole.TypeScriptData => "TypeScript data",
            LensFileRole.PatentPdf => "patent PDF",
            _ => "unknown",
        };
    }
}
