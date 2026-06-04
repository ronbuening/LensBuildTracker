using LensTracker.Core.Domain;
using LensTracker.Core.Scanning;
using LensTracker.Store;

namespace LensTracker.Cli;

public sealed class DiagnosticReportWriter
{
    private static readonly LensFileRole[] ExpectedRoles =
    [
        LensFileRole.PatentPdf,
        LensFileRole.AnalysisMarkdown,
        LensFileRole.TypeScriptData,
    ];

    public void Write(
        StagingFolderScanResult scanResult,
        IReadOnlyList<TrackedLensFile> trackedFiles,
        string databasePath,
        TextWriter writer)
    {
        writer.WriteLine("LensBuildTracker diagnostic scan");
        writer.WriteLine($"Staging folder: {scanResult.RootPath}");
        writer.WriteLine($"Database: {databasePath}");
        writer.WriteLine($"Scanned at: {scanResult.ScannedAt:u}");
        writer.WriteLine($"Lenses: {scanResult.Lenses.Count}");
        writer.WriteLine();

        if (scanResult.Lenses.Count == 0)
        {
            writer.WriteLine("No grouped lenses found.");
            writer.WriteLine();
        }
        else
        {
            foreach (var lens in scanResult.Lenses.OrderBy(lens => lens.DisplayName, StringComparer.OrdinalIgnoreCase))
            {
                WriteLens(lens, writer);
                writer.WriteLine();
            }
        }

        WriteUnassignedPatentFiles(scanResult.UnassignedPatentFiles, writer);
        writer.WriteLine();
        WriteUnknownFiles(scanResult.UnknownFiles, writer);
        writer.WriteLine();
        WritePreviouslyTrackedMissingFiles(trackedFiles, writer);
    }

    private static void WriteLens(LensRecord lens, TextWriter writer)
    {
        var warnings = lens.LifecycleStatus.Messages.Count(message => message.Severity == ValidationSeverity.Warning);
        var errors = lens.LifecycleStatus.Messages.Count(message => message.Severity == ValidationSeverity.Error);
        var missingRoles = ExpectedRoles
            .Where(role => lens.Files.All(file => file.Role != role))
            .Select(GetRoleLabel)
            .ToList();

        writer.WriteLine($"Lens: {lens.DisplayName}");
        writer.WriteLine($"  Key: {lens.NormalizedLensKey}");
        writer.WriteLine($"  Stage: {lens.LifecycleStatus.Stage}");
        writer.WriteLine($"  Health: {lens.LifecycleStatus.Health}");
        writer.WriteLine($"  Warnings: {warnings}");
        writer.WriteLine($"  Errors: {errors}");
        writer.WriteLine($"  Missing expected files: {FormatListOrNone(missingRoles)}");
        WriteFiles(lens.Files, writer);
        writer.WriteLine($"  Patent references: {FormatListOrNone(lens.PatentReferences.Select(reference => reference.NormalizedValue))}");
        WriteMessages(lens.LifecycleStatus.Messages, writer);
        writer.WriteLine($"  Next action: {lens.LifecycleStatus.NextAction}");
    }

    private static void WriteFiles(IReadOnlyList<LensFile> files, TextWriter writer)
    {
        writer.WriteLine("  Files:");
        if (files.Count == 0)
        {
            writer.WriteLine("    none");
            return;
        }

        foreach (var file in files
            .OrderBy(file => GetRoleSortOrder(file.Role))
            .ThenBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(file => file.FileName, StringComparer.Ordinal))
        {
            writer.WriteLine($"    - {GetRoleLabel(file.Role)}: {file.FileName}");
        }
    }

    private static void WriteMessages(IReadOnlyList<ValidationMessage> messages, TextWriter writer)
    {
        writer.WriteLine("  Messages:");
        if (messages.Count == 0)
        {
            writer.WriteLine("    none");
            return;
        }

        foreach (var message in messages
            .OrderByDescending(message => message.Severity)
            .ThenBy(message => message.Code, StringComparer.Ordinal))
        {
            writer.WriteLine($"    - {message.Severity} {message.Code}: {message.Message}");
            if (!string.IsNullOrWhiteSpace(message.FilePath))
            {
                writer.WriteLine($"      File: {Path.GetFileName(message.FilePath)}");
            }

            if (!string.IsNullOrWhiteSpace(message.Evidence))
            {
                writer.WriteLine($"      Evidence: {message.Evidence}");
            }
        }
    }

    private static void WriteUnassignedPatentFiles(IReadOnlyList<LensFile> files, TextWriter writer)
    {
        if (files.Count == 0)
        {
            writer.WriteLine("Unassigned patent PDFs: none");
            return;
        }

        writer.WriteLine($"Unassigned patent PDFs ({files.Count}):");
        foreach (var file in files.OrderBy(file => file.FileName, StringComparer.OrdinalIgnoreCase))
        {
            writer.WriteLine($"  - {file.FileName}");
            writer.WriteLine($"    References: {FormatListOrNone(file.PatentReferences.Select(reference => reference.NormalizedValue))}");
        }
    }

    private static void WriteUnknownFiles(IReadOnlyList<LensFile> files, TextWriter writer)
    {
        if (files.Count == 0)
        {
            writer.WriteLine("Unknown files: none");
            return;
        }

        writer.WriteLine($"Unknown files ({files.Count}):");
        foreach (var file in files.OrderBy(file => file.FileName, StringComparer.OrdinalIgnoreCase))
        {
            writer.WriteLine($"  - {file.FileName}");
        }
    }

    private static void WritePreviouslyTrackedMissingFiles(IReadOnlyList<TrackedLensFile> trackedFiles, TextWriter writer)
    {
        var missingFiles = trackedFiles
            .Where(file => !file.IsActive || file.MissingAt.HasValue)
            .OrderBy(file => file.FileName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(file => file.FileName, StringComparer.Ordinal)
            .ToList();

        if (missingFiles.Count == 0)
        {
            writer.WriteLine("Previously tracked missing files: none");
            return;
        }

        writer.WriteLine($"Previously tracked missing files ({missingFiles.Count}):");
        foreach (var file in missingFiles)
        {
            writer.WriteLine($"  - {GetRoleLabel(file.Role)}: {file.FileName}");
        }
    }

    private static string FormatListOrNone(IEnumerable<string> values)
    {
        var distinctValues = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(value => value, StringComparer.OrdinalIgnoreCase)
            .ThenBy(value => value, StringComparer.Ordinal)
            .ToList();

        return distinctValues.Count == 0
            ? "none"
            : string.Join(", ", distinctValues);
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

    private static string GetRoleLabel(LensFileRole role)
    {
        return role switch
        {
            LensFileRole.PatentPdf => "Patent PDF",
            LensFileRole.AnalysisMarkdown => "Analysis Markdown",
            LensFileRole.TypeScriptData => "TypeScript data",
            _ => "Unknown",
        };
    }
}
