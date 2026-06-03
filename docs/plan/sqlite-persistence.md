# SQLite Persistence

SQLite persistence lives in `LensTracker.Store`. It should store scan facts and history without owning domain inference.

## Migration Approach

- Use a small explicit migration runner.
- Store applied migrations in `schema_migrations`.
- Keep migrations deterministic and checked into source.
- Use temp databases for tests.

## Tables

`schema_migrations`

- Applied migration id, name, and timestamp.

`settings`

- Local app settings, including last selected folders.
- Store values as JSON where useful.

`lens_records`

- Stable lens identity, normalized key, display name, timestamps, notes.

`lens_files`

- File role, paths, fingerprint, first/last seen timestamps, missing timestamp, classification confidence.

`lens_file_links`

- Links between lenses and files.
- Stores link type, confidence, manual assignment flag, and active flag.

`patent_references`

- Extracted patent references linked to files and optionally lenses.
- Includes raw text, normalized number, jurisdiction, kind code, example label, source, and confidence.

`lifecycle_snapshots`

- Historical lifecycle stage, health, next action, counts, input fingerprint, computed timestamp.

`validation_messages`

- Messages attached to lifecycle snapshots.
- Includes severity, code, message, optional file id, and evidence JSON.

`repo_configs`

- Selected LensVisualizer path, detected repo root, package.json path, lens-data path, timestamps.

`repo_scripts`

- Discovered npm scripts for a repo config.

`repo_validation_runs`

- Script execution history, exit code, status, logs, input fingerprints.

`deployment_records`

- Target paths, deployed hashes, deployment comparison status, last checked timestamp.

## Repository Classes

- `SqliteConnectionFactory`
- `MigrationRunner`
- `LensRepository`
- `FileRepository`
- `SettingsRepository`
- `ValidationRunRepository`
- `DeploymentRepository`

## Persistence Rules

- Preserve file identity across scans when fingerprints match.
- Store original paths and normalized paths.
- Mark missing files instead of deleting historical state.
- Store manual links separately from inferred links.
- Store lifecycle snapshots rather than overwriting all validation history.
