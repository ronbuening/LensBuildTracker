using LensTracker.Core.Domain;

namespace LensTracker.Core.Lifecycle;

public sealed class LifecycleInferrer
{
    public LifecycleStatus Infer(
        IReadOnlyCollection<LensFile> files,
        IEnumerable<ValidationMessage>? existingMessages = null,
        DateTimeOffset? computedAt = null)
    {
        var messages = existingMessages?.ToList() ?? [];
        var pdfFiles = files.Where(file => file.Role == LensFileRole.PatentPdf).ToList();
        var analysisFiles = files.Where(file => file.Role == LensFileRole.AnalysisMarkdown).ToList();
        var dataFiles = files.Where(file => file.Role == LensFileRole.TypeScriptData).ToList();

        var pdfReferences = CollectReferenceValues(pdfFiles);
        var analysisReferences = CollectReferenceValues(analysisFiles);
        var dataReferences = CollectReferenceValues(dataFiles);

        if (analysisFiles.Count > 0 && analysisReferences.Count == 0)
        {
            messages.Add(new ValidationMessage(
                "missing-analysis-patent-reference",
                ValidationSeverity.Warning,
                "Analysis Markdown does not cite a patent reference.",
                analysisFiles[0].AbsolutePath));
        }

        if (analysisFiles.Count > 0 && pdfFiles.Count == 0)
        {
            messages.Add(new ValidationMessage(
                "missing-linked-patent-pdf",
                ValidationSeverity.Warning,
                "No linked patent PDF was found for this lens.",
                analysisFiles[0].AbsolutePath));
        }

        if (analysisReferences.Count > 0 && pdfReferences.Count > 0 && !analysisReferences.Overlaps(pdfReferences))
        {
            messages.Add(new ValidationMessage(
                "mismatched-patent-reference",
                ValidationSeverity.Warning,
                "Linked patent PDF and analysis Markdown cite different patent references.",
                analysisFiles.FirstOrDefault()?.AbsolutePath ?? pdfFiles[0].AbsolutePath,
                $"PDF: {string.Join(", ", pdfReferences.Order())}; analysis: {string.Join(", ", analysisReferences.Order())}"));
        }

        if (analysisReferences.Count > 0 && dataReferences.Count > 0 && !analysisReferences.Overlaps(dataReferences))
        {
            messages.Add(new ValidationMessage(
                "mismatched-data-patent-reference",
                ValidationSeverity.Warning,
                "Analysis Markdown and TypeScript data cite different patent references.",
                dataFiles[0].AbsolutePath,
                $"Analysis: {string.Join(", ", analysisReferences.Order())}; data: {string.Join(", ", dataReferences.Order())}"));
        }

        if (dataFiles.Count > 0 && analysisFiles.Count == 0)
        {
            messages.Add(new ValidationMessage(
                "missing-analysis-markdown",
                ValidationSeverity.Warning,
                "TypeScript data exists without a linked analysis Markdown file.",
                dataFiles[0].AbsolutePath));
        }

        AddStaleDataWarnings(messages, analysisFiles, dataFiles);

        var analysisVerifiedAgainstPatent = analysisReferences.Count > 0
            && pdfReferences.Count > 0
            && analysisReferences.Overlaps(pdfReferences);

        var stage = InferStage(pdfFiles, analysisFiles, dataFiles, analysisVerifiedAgainstPatent);
        var health = InferHealth(stage, messages);

        return new LifecycleStatus(
            stage,
            health,
            messages,
            GetNextAction(stage, health),
            computedAt ?? DateTimeOffset.UtcNow);
    }

    private static LifecycleStage InferStage(
        IReadOnlyCollection<LensFile> pdfFiles,
        IReadOnlyCollection<LensFile> analysisFiles,
        IReadOnlyCollection<LensFile> dataFiles,
        bool analysisVerifiedAgainstPatent)
    {
        if (dataFiles.Count > 0)
        {
            return LifecycleStage.TypeScriptDataPresent;
        }

        if (analysisVerifiedAgainstPatent)
        {
            return LifecycleStage.AnalysisVerifiedAgainstPatent;
        }

        if (analysisFiles.Count > 0)
        {
            return LifecycleStage.AnalysisMarkdownPresent;
        }

        return pdfFiles.Count > 0
            ? LifecycleStage.PatentPdfPresent
            : LifecycleStage.Uninitialized;
    }

    private static LifecycleHealth InferHealth(LifecycleStage stage, IReadOnlyCollection<ValidationMessage> messages)
    {
        if (messages.Any(message => message.Severity == ValidationSeverity.Error))
        {
            return LifecycleHealth.Blocked;
        }

        if (messages.Any(message => message.Severity == ValidationSeverity.Warning))
        {
            return LifecycleHealth.Warning;
        }

        return stage == LifecycleStage.Uninitialized
            ? LifecycleHealth.Unknown
            : LifecycleHealth.Clean;
    }

    private static string GetNextAction(LifecycleStage stage, LifecycleHealth health)
    {
        if (health is LifecycleHealth.Warning or LifecycleHealth.Blocked)
        {
            return "Review validation messages before continuing.";
        }

        return stage switch
        {
            LifecycleStage.Uninitialized => "Add a patent PDF, analysis Markdown, or TypeScript data file.",
            LifecycleStage.PatentPdfPresent => "Create or link analysis Markdown.",
            LifecycleStage.AnalysisMarkdownPresent => "Link the patent PDF and verify the analysis reference.",
            LifecycleStage.AnalysisVerifiedAgainstPatent => "Create or link TypeScript data.",
            LifecycleStage.TypeScriptDataPresent => "Run structural validation in a later phase.",
            _ => "Continue to the next validation phase.",
        };
    }

    private static HashSet<string> CollectReferenceValues(IEnumerable<LensFile> files)
    {
        return files
            .SelectMany(file => file.PatentReferences)
            .Select(reference => reference.NormalizedValue)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static void AddStaleDataWarnings(
        ICollection<ValidationMessage> messages,
        IReadOnlyCollection<LensFile> analysisFiles,
        IReadOnlyCollection<LensFile> dataFiles)
    {
        if (analysisFiles.Count == 0 || dataFiles.Count == 0)
        {
            return;
        }

        var latestAnalysisModifiedAt = analysisFiles.Max(file => file.Fingerprint.LastModifiedAt);
        foreach (var dataFile in dataFiles.Where(file => file.Fingerprint.LastModifiedAt < latestAnalysisModifiedAt))
        {
            messages.Add(new ValidationMessage(
                "data-older-than-analysis",
                ValidationSeverity.Warning,
                "TypeScript data is older than the linked analysis Markdown.",
                dataFile.AbsolutePath,
                $"Data modified {dataFile.Fingerprint.LastModifiedAt:u}; latest analysis modified {latestAnalysisModifiedAt:u}."));
        }
    }
}
