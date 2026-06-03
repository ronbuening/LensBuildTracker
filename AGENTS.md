# Agent Guide

This file is duplicated in `AGENTS.md` and `CLAUDE.md`. Keep both files in sync.

## Project Purpose

LensBuildTracker is a Mac-first desktop utility for tracking lens patent files through the LensVisualizer deployment pipeline.

The first useful version should answer:

> For each lens, what files exist, what stage is it in, what is missing, what is inconsistent, and is it safe to deploy?

## Current State

The repository has the initial .NET/Avalonia solution skeleton.

Existing source is intentionally minimal and generated:

- `LensBuildTracker.slnx`
- Shared build and editor settings
- Project folders in `src/`
- Test project in `tests/`
- Planning docs in `docs/`

Do not assume application behavior exists yet; domain models, scanning, persistence, LensVisualizer integration, and UI workflows still need implementation.

## Progressive Disclosure

Start with `docs/project-plan.md`. It is the index for all project planning docs.

Read only the topic docs relevant to the task:

- `docs/plan/architecture.md` for project layout and dependency direction.
- `docs/plan/lifecycle.md` for stages, warnings, and readiness.
- `docs/plan/file-matching-and-normalization.md` for scanning, grouping, and patent extraction.
- `docs/plan/domain-model.md` for C# records, enums, and status objects.
- `docs/plan/sqlite-persistence.md` for migrations, repositories, and stored state.
- `docs/plan/lensvisualizer-integration.md` for external repo detection, npm scripts, Git status, and deployment planning.
- `docs/plan/ui-and-mvp.md` for Avalonia UI and MVP boundaries.
- `docs/plan/testing-strategy.md` for tests and fixtures.
- `docs/plan/implementation-phases.md` for milestone order.
- `docs/plan/development-standards.md` for coding conventions.
- `docs/setup.md` for bootstrap commands and environment setup.

Prefer pointers to docs over copying large sections into new files.

## Architecture Rules

- Keep `LensTracker.Core` independent of UI, SQLite, and shell execution.
- Keep scanner and lifecycle logic out of Avalonia view models.
- Keep lifecycle inference out of persistence repositories.
- Inspect the selected LensVisualizer checkout instead of assuming paths or scripts.
- Do not modify LensVisualizer unless the user explicitly asks.
- Do not silently auto-fix, move, or copy lens files in the MVP.
- If readiness is uncertain, report warning or needs review rather than ready.

## Implementation Rules

- Use C# and Avalonia for the desktop app.
- Use SQLite for persistence.
- Use MVVM for Avalonia.
- Use nullable reference types.
- Prefer small composable services.
- Prefer deterministic tests with fixture folders.
- Store user-selected paths in local settings, not source code.

## Verification

Before the solution exists, follow `docs/setup.md`.

After the solution exists, default verification should include:

- `dotnet build`
- `dotnet test`

Run LensVisualizer npm scripts only after discovering them from its `package.json`. Do not run `npm install` or `npm ci` without explicit user approval.

## Compaction Notes

When summarizing active work, preserve:

- Modified files.
- Relevant topic docs read.
- Current phase or issue.
- Commands run and their results.
- Open questions or blockers.
