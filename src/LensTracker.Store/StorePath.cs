using System.Text;

namespace LensTracker.Store;

internal static class StorePath
{
    public static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path).Normalize(NormalizationForm.FormC);
        var trimmedPath = fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        return (trimmedPath.Length == 0 ? fullPath : trimmedPath).ToLowerInvariant();
    }
}
