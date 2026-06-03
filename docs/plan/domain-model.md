# Domain Model

Domain models live in `LensTracker.Core`. They should be explicit status objects, not stringly typed dictionaries.

## Core Records

`LensRecord`

- Stable lens identity.
- Normalized lens key.
- Display name.
- Linked files.
- Patent references.
- Lifecycle status.
- Deployment status.

`LensFile`

- File role.
- Absolute path and filename.
- Fingerprint.
- Lens key candidate.
- Extracted patent references.
- First seen, last seen, and missing timestamps.

`PatentReference`

- Raw text.
- Normalized patent or publication number.
- Jurisdiction.
- Kind code.
- Source file.
- Confidence.
- Optional example label.

`LifecycleStatus`

- Stage.
- Health.
- Validation messages.
- Next action.
- Computed timestamp.

`ValidationMessage`

- Code.
- Severity.
- Human-readable message.
- Optional file link.
- Evidence.

`RepoValidationRun`

- Repo path.
- Script name and command.
- Exit code.
- Start and end timestamps.
- Input fingerprint.
- Log paths.

`FileFingerprint`

- Size in bytes.
- Last modified timestamp.
- SHA-256 hash.
- Scan timestamp.

## Supporting Enums

`LensFileRole`

- `PatentPdf`
- `AnalysisMarkdown`
- `TypeScriptData`
- `Unknown`

`LifecycleStage`

- See [Lifecycle Model](lifecycle.md).

`LifecycleHealth`

- `Unknown`
- `Clean`
- `Warning`
- `Blocked`

`ValidationSeverity`

- `Info`
- `Warning`
- `Error`

`DeploymentStatus`

- `Unknown`
- `NotMapped`
- `NotDeployed`
- `DeployedCurrent`
- `DeployedDifferent`

## Modeling Requirements

The model must support:

- Multiple PDFs associated with one lens.
- One patent containing multiple examples.
- One lens mapped to one specific patent example.
- Missing files.
- Renamed files.
- Stale generated files.
- Analysis updated after data generation.
- Data updated after analysis.
- Deployed files differing from staging files.
