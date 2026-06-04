using LensTracker.Core.Domain;

namespace LensTracker.Store;

public sealed record TrackedLensFile(
    string FileId,
    string RootPath,
    LensFileRole Role,
    string AbsolutePath,
    string NormalizedPath,
    string FileName,
    FileFingerprint Fingerprint,
    string? LensKeyCandidate,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    DateTimeOffset? MissingAt,
    bool IsActive);
