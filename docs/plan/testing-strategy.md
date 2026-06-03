# Testing Strategy

Tests should be written before or alongside implementation. Prefer deterministic fixture folders.

## Core Tests

- Lens identifier normalization.
- Patent number extraction from filenames.
- Patent number extraction from Markdown contents.
- Analysis and TypeScript grouping by normalized key.
- PDF linking through patent references.
- Missing file detection.
- Stale analysis/data detection by modified time and hash.
- Mismatched patent reference detection.
- Duplicate candidate detection.
- Case collision detection.

## Store Tests

- SQLite migration creation.
- Persist and reload lens records.
- Persist and reload file fingerprints.
- Persist missing files.
- Persist renamed files.
- Persist lifecycle snapshots.
- Persist validation messages.

## LensVisualizer Tests

- Repo root detection using fixture directories.
- `package.json` npm script discovery.
- Missing script handling.
- Lens data directory detection.
- Git status parsing or LibGit2Sharp behavior.

## CLI Tests

- Diagnostic scan command with a fixture folder.
- Expected output contains stage, warnings, missing files, and next action.
- Invalid path returns a useful failure.

## UI View Model Tests

- Table rows map lifecycle states correctly.
- Stage filters return expected lenses.
- Warning/error filters return expected lenses.
- Detail view exposes files, references, warnings, and next action.
