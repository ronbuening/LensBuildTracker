# Implementation Phases

Use [Setup And Bootstrap](../setup.md) for exact commands.

Current completed baseline:

- Phase 0 complete.
- Phase 1 complete.
- Phase 2 complete for the first Core-only scanner/lifecycle slice.

Next planned phase:

- Phase 3: SQLite Persistence.

## Phase 0: Confirm Assumptions

Goal:

- Confirm repo state, .NET SDK, Avalonia templates, and target framework.

Acceptance:

- Plan is approved.
- Target framework is selected.
- LensVisualizer local path is known before integration work.

## Phase 1: Solution Skeleton And Domain Models

Goal:

- Create solution and projects.
- Add shared build settings.
- Add domain records and enums.

Acceptance:

- `dotnet build` passes.
- `dotnet test` passes.
- Nullable reference types are enabled.

## Phase 2: Scanner And Lifecycle Inference

Goal:

- Detect files.
- Extract lens and patent candidates.
- Group files into lens records.
- Infer lifecycle stage and warnings.

Acceptance:

- Fixture folders produce deterministic records and lifecycle statuses.

Implemented scope:

- Recursive read-only staging folder scan.
- File classification for PDFs, `.analysis.md`, `.data.ts`, and unknown files.
- Lens key normalization, patent reference extraction, grouping, PDF linking by patent reference, unassigned PDF reporting, and lifecycle inference through `TypeScriptDataPresent`.
- Warnings for missing linked PDF, missing analysis patent reference, mismatched references, ambiguous PDF matches, duplicate candidates, case collisions, and data older than analysis.

## Phase 3: SQLite Persistence

Goal:

- Persist scan state, fingerprints, links, lifecycle snapshots, and settings.

Acceptance:

- Repeated scans preserve identity where fingerprints match.
- SQLite tests use deterministic temp databases.

## Phase 4: CLI Diagnostic Runner

Goal:

- Provide a `scan <folder>` command before UI work.

Acceptance:

- CLI prints lens name, stage, warnings, missing files, and next action.

## Phase 5: Avalonia UI

Goal:

- Build the first desktop UI for scanning and inspecting lens status.

Acceptance:

- User can choose a staging folder, rescan, view the table, and inspect details.

## Phase 6: LensVisualizer Detection

Goal:

- Detect repo root, package scripts, and likely data locations.

Acceptance:

- Selected repo path resolves to root.
- Scripts are listed as available or unavailable.
- Candidate lens data path is shown.

## Phase 7: Validation Runs And Git Status

Goal:

- Run discovered validation scripts on request and store results.
- Read Git status.

Acceptance:

- Results are persisted.
- Current validation status is tied to input fingerprints.

## Phase 8: Deployment Preparation

Goal:

- Show intended target paths, file differences, and deployment readiness.

Acceptance:

- App explains what would be deployed without copying or modifying LensVisualizer.

## Phase 9: macOS Packaging

Goal:

- Produce a local `.app` build for macOS Apple Silicon.

Acceptance:

- Local macOS app bundle builds and launches.
- Notarization remains out of scope unless explicitly requested.
