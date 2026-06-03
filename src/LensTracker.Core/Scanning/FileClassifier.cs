using LensTracker.Core.Domain;

namespace LensTracker.Core.Scanning;

public static class FileClassifier
{
    public static LensFileRole Classify(string path)
    {
        var fileName = Path.GetFileName(path);

        if (fileName.EndsWith(".analysis.md", StringComparison.OrdinalIgnoreCase))
        {
            return LensFileRole.AnalysisMarkdown;
        }

        if (fileName.EndsWith(".data.ts", StringComparison.OrdinalIgnoreCase))
        {
            return LensFileRole.TypeScriptData;
        }

        if (fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
        {
            return LensFileRole.PatentPdf;
        }

        return LensFileRole.Unknown;
    }
}
