# Architecture

LensBuildTracker should be a local desktop app with domain logic separated from UI, persistence, and external repo integration.

## Solution Layout

```text
LensBuildTracker.slnx
Directory.Build.props
.editorconfig
src/
  LensTracker.Core/
  LensTracker.Store/
  LensTracker.LensVisualizer/
  LensTracker.Cli/
  LensTracker.App/
tests/
  LensTracker.Tests/
```

## Project Responsibilities

`LensTracker.Core`

- Domain models.
- File scanning.
- Patent and lens matching.
- Lifecycle inference.
- Validation rules.
- No UI, SQLite, or shell execution dependencies.

`LensTracker.Store`

- SQLite schema.
- Migrations.
- Repository classes.
- Local settings.
- File hash and status persistence.

`LensTracker.LensVisualizer`

- LensVisualizer repo detection.
- `package.json` npm script discovery.
- Read-only Git status.
- Validation command execution when requested.
- Deployment target mapping and comparison.

`LensTracker.Cli`

- Diagnostic runner before the UI is complete.
- Useful for fixture-driven scanner and lifecycle verification.

`LensTracker.App`

- Avalonia desktop UI.
- MVVM.
- Folder selection.
- Lens lifecycle table.
- Detail panel.
- Rescan and validation actions.

`LensTracker.Tests`

- Unit tests for scanner, matching, lifecycle, persistence, and LensVisualizer detection.

## Dependency Direction

```text
LensTracker.Core has no project dependencies.
LensTracker.Store depends on Core.
LensTracker.LensVisualizer depends on Core.
LensTracker.Cli depends on Core, Store, and LensVisualizer.
LensTracker.App depends on Core, Store, and LensVisualizer.
LensTracker.Tests references target projects directly.
```

## Architecture Rules

- Keep domain logic independent of Avalonia.
- Keep UI logic out of scanner classes.
- Keep lifecycle inference out of repositories.
- Inspect LensVisualizer instead of assuming its layout.
- Do not modify LensVisualizer unless explicitly instructed.
- Keep the MVP read-first and conservative.
