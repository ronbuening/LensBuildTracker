namespace LensTracker.Core.Domain;

public sealed record LensRecord(
    string Id,
    string NormalizedLensKey,
    string DisplayName,
    IReadOnlyList<LensFile> Files,
    IReadOnlyList<PatentReference> PatentReferences,
    LifecycleStatus LifecycleStatus,
    DeploymentStatus DeploymentStatus);

public sealed record LensFile(
    LensFileRole Role,
    string AbsolutePath,
    string FileName,
    FileFingerprint Fingerprint,
    string? LensKeyCandidate,
    IReadOnlyList<PatentReference> PatentReferences,
    DateTimeOffset? FirstSeenAt = null,
    DateTimeOffset? LastSeenAt = null,
    DateTimeOffset? MissingAt = null);

public sealed record PatentReference(
    string RawText,
    string NormalizedValue,
    string Jurisdiction,
    string? KindCode,
    string SourceFile,
    double Confidence,
    string? ExampleLabel = null);

public sealed record LifecycleStatus(
    LifecycleStage Stage,
    LifecycleHealth Health,
    IReadOnlyList<ValidationMessage> Messages,
    string NextAction,
    DateTimeOffset ComputedAt);

public sealed record ValidationMessage(
    string Code,
    ValidationSeverity Severity,
    string Message,
    string? FilePath = null,
    string? Evidence = null);

public sealed record RepoValidationRun(
    string RepoPath,
    string ScriptName,
    string Command,
    int? ExitCode,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    string InputFingerprint,
    IReadOnlyList<string> LogPaths);

public sealed record FileFingerprint(
    long SizeInBytes,
    DateTimeOffset LastModifiedAt,
    string Sha256Hash,
    DateTimeOffset ScannedAt);
