namespace LensTracker.Core.Domain;

public enum LensFileRole
{
    PatentPdf,
    AnalysisMarkdown,
    TypeScriptData,
    Unknown,
}

public enum LifecycleStage
{
    Uninitialized,
    PatentPdfPresent,
    AnalysisMarkdownPresent,
    AnalysisVerifiedAgainstPatent,
    TypeScriptDataPresent,
    TypeScriptDataStructurallyValid,
    LensVisualizerValidationPassed,
    ReadyForDeployment,
    DeployedToLensVisualizer,
}

public enum LifecycleHealth
{
    Unknown,
    Clean,
    Warning,
    Blocked,
}

public enum ValidationSeverity
{
    Info,
    Warning,
    Error,
}

public enum DeploymentStatus
{
    Unknown,
    NotMapped,
    NotDeployed,
    DeployedCurrent,
    DeployedDifferent,
}
