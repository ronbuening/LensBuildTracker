# Risks And Edge Cases

| Risk | Mitigation |
| --- | --- |
| Two lenses have similar names | Use normalized keys plus confidence scores. Mark duplicates and near matches as warnings. |
| One patent contains several embodiments/examples | Store an example label. Require explicit example mapping when ambiguous. |
| Analysis references the wrong patent | Block the verified-analysis stage and report a patent mismatch warning. |
| Data file generated from stale analysis | Compare data and analysis modified times in the Core scanner; use fingerprints when persistence is added. Warn or block depending on policy. |
| PDF filename is not a patent number | Keep it as an unassigned PDF. Allow later content match or manual assignment. |
| Multiple patents describe the same commercial lens | Allow multiple patent references per lens and mark one primary reference when known. |
| LensVisualizer changes file conventions | Inspect repo structure and package scripts every time. Avoid fixed paths. |
| npm scripts fail for unrelated repo reasons | Store run results and logs. Mark validation unknown or failed without auto-changing files. |
| Git working tree is already dirty | Report read-only warning. Do not auto-reset, auto-commit, or auto-stash. |
| Case-sensitive versus case-insensitive filesystems | Store original and normalized paths. Detect case collisions. |
| macOS file permission issues | Surface inaccessible paths as scan errors with clear next action. |
| Files are copied slowly and read partially | Skip files whose size or modified time changes during scan. Retry on next scan. |
| User renames tracked files | Use fingerprints to link continuity. Mark old path missing and new path active. |
| PDF belongs to multiple possible lenses | Keep ambiguous candidates and require manual assignment later. |
| Analysis file omits patent number | Warn and keep lifecycle below verified analysis. |
| Data file mentions several patents | Prefer explicit fields if present. Otherwise warn about ambiguity. |
