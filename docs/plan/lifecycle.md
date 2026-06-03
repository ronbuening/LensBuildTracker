# Lifecycle Model

Lifecycle stage and warnings/errors are separate concepts. A lens can be at a later stage while still carrying warnings.

## Status Shape

`LifecycleStage`

- `Uninitialized`
- `PatentPdfPresent`
- `AnalysisMarkdownPresent`
- `AnalysisVerifiedAgainstPatent`
- `TypeScriptDataPresent`
- `TypeScriptDataStructurallyValid`
- `LensVisualizerValidationPassed`
- `ReadyForDeployment`
- `DeployedToLensVisualizer`

`LifecycleHealth`

- `Unknown`
- `Clean`
- `Warning`
- `Blocked`

## Stage Inference

Current Phase 2 implementation infers stages through `TypeScriptDataPresent`. Later stages require structural TypeScript validation, LensVisualizer integration, validation runs, deployment mapping, and deployed-file comparison.

`Uninitialized`

- No linked PDF, analysis Markdown, or TypeScript data file exists.

`PatentPdfPresent`

- At least one PDF candidate is linked to the lens.

`AnalysisMarkdownPresent`

- A `.analysis.md` file is linked to the lens.

`AnalysisVerifiedAgainstPatent`

- The analysis file references the linked patent number or publication number.

`TypeScriptDataPresent`

- A `.data.ts` file is linked to the lens.

`TypeScriptDataStructurallyValid`

- The data file passes lightweight structural checks.

`LensVisualizerValidationPassed`

- Relevant LensVisualizer validation scripts passed for current file fingerprints.

`ReadyForDeployment`

- Required files are present, current, mapped, and free of blocking errors.

`DeployedToLensVisualizer`

- LensVisualizer contains deployed files matching staged fingerprints.

## Warning Examples

- Mismatched patent number.
- Missing analysis patent reference.
- Missing linked patent PDF.
- Invalid filename.
- Ambiguous PDF match.
- Duplicate normalized candidate.
- Case collision.
- TypeScript validation failure.
- Data file older than analysis file.

## Readiness Rules

A lens is ready for deployment only when:

- PDF, analysis, and data files are linked.
- The analysis cites the linked patent.
- The data file is current relative to the analysis file.
- The LensVisualizer repo is detected.
- The intended target location is known.
- Selected LensVisualizer validation scripts pass.
- Deployment target files are missing or match the expected update plan.
- No blocking errors exist.

If the tracker is uncertain, report `Warning` or `Blocked`, not `ReadyForDeployment`.
