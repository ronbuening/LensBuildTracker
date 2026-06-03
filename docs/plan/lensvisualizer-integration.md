# LensVisualizer Integration

The tracker integrates with a selected local LensVisualizer checkout. It should inspect that repo instead of assuming internal paths or scripts.

## Detection

From a selected path:

- Walk upward to find `.git`.
- Walk upward to find `package.json`.
- Treat the shared parent as the repo root when both are present.
- Parse `package.json` with `System.Text.Json`.
- Discover npm scripts.
- Scan for directories containing `.data.ts` files.
- Inspect existing `.data.ts` files to infer export conventions.
- Detect adjacent `.analysis.md` usage if present.
- Detect likely metadata generation scripts by script names and output patterns.

## Script Discovery

Supported capabilities are discovered from `package.json`, not hard-coded.

Common scripts to classify when present:

- `typecheck`
- `lint`
- `test`
- `build`
- `generate:metadata`
- Similar metadata-generation names

Missing scripts are unavailable capabilities, not validation failures.

## Validation Runs

The tracker may run discovered scripts only when requested by the user.

Record:

- Script name.
- Command.
- Repo path.
- Exit code.
- Start and end timestamps.
- Input fingerprints.
- Stdout and stderr log paths.

Rules:

- Do not run `npm install` or `npm ci` unless explicitly requested.
- Do not modify LensVisualizer in the MVP.
- If npm fails for unrelated repo reasons, store the failure and report validation as failed or unknown.
- Tie validation status to current file fingerprints.

## Git Status

Git checks are read-only in the MVP.

Report:

- Current branch.
- Dirty or clean working tree.
- Changed files relevant to lens data, if detectable.
- Whether target deployment paths already differ from staged files.

Do not auto-reset, auto-stash, auto-commit, or auto-push.

## Deployment Mapping

Deployment planning should show:

- Candidate target `.data.ts` path.
- Candidate adjacent `.analysis.md` path if convention exists.
- Hash comparison between staged and deployed files.
- Blocking warnings when target paths are ambiguous.
