# UI And MVP Scope

The first UI should be a practical Avalonia desktop tool, not a landing page or web app.

## Main Window

```text
Top toolbar:
  Staging folder picker
  LensVisualizer repo picker
  Rescan
  Validate

Left filter rail:
  Search
  Lifecycle stage
  Warnings/errors
  Deployment status

Center:
  Lens lifecycle table

Right detail panel:
  Selected lens summary
  File status
  Patent references
  Warnings/errors
  Validation runs
  Next action
```

## Table Columns

- Lens name.
- Patent number.
- PDF status.
- Analysis status.
- Data status.
- Validation status.
- Deployment status.
- Last modified.
- Warning count.
- Next action.

## Detail Panel

Show the three expected file groups clearly:

- Patent PDF.
- Analysis Markdown.
- TypeScript data file.

Also show:

- Lifecycle stage.
- Deployment status.
- Patent references.
- Warnings and errors.
- Last validation runs.
- Clear next required action.

## MVP Includes

- Manual folder selection.
- Manual rescan.
- File detection.
- Lens grouping.
- Lifecycle stage inference.
- SQLite persistence.
- Basic Avalonia table UI.
- Basic warnings.
- Basic LensVisualizer repo detection.
- Read-only Git status.
- Read-only npm script discovery.
- CLI diagnostic runner.

## MVP Excludes

- Automatic Git commits.
- Automatic deployment or copying into LensVisualizer.
- Live file watching.
- Notarized macOS distribution.
- Complex TypeScript AST parsing.
- Full patent PDF parsing beyond filename, hash, and basic metadata.
- Cloud sync.
- Web UI.

## Safe To Deploy Answer

The first MVP can report:

- `safe`
- `not safe`
- `unknown`

A fully reliable `safe` answer requires validation runs and target deployment checks.
