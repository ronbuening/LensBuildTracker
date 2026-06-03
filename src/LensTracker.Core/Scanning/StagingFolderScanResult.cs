using LensTracker.Core.Domain;

namespace LensTracker.Core.Scanning;

public sealed record StagingFolderScanResult(
    string RootPath,
    IReadOnlyList<LensRecord> Lenses,
    IReadOnlyList<LensFile> UnassignedPatentFiles,
    IReadOnlyList<LensFile> UnknownFiles,
    DateTimeOffset ScannedAt);
