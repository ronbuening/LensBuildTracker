# Development Standards

Use these standards unless there is a strong reason to adjust them.

## C# And .NET

- Use modern C#.
- Enable nullable reference types.
- Treat warnings seriously.
- Prefer explicit status objects over stringly typed status.
- Keep services small and composable.
- Use dependency injection where helpful, without over-engineering early phases.

## Avalonia

- Use MVVM.
- Keep domain logic independent of Avalonia.
- Keep UI logic out of scanner and persistence classes.
- Store selected paths in local settings, not source code.

## Scanning And Validation

- Avoid hard-coded absolute paths.
- Prefer deterministic tests with fixture folders.
- Do not silently auto-fix, move, or copy files in the MVP.
- Log validation results clearly.
- Be conservative: if uncertain, mark a lens as warning or needs review, not ready.

## LensVisualizer

- Inspect the selected repo before assuming paths or scripts.
- Prefer running LensVisualizer's real scripts when available.
- Do not reimplement LensVisualizer validation logic unnecessarily.
- Do not modify LensVisualizer unless explicitly instructed.

## Documentation

- Keep topic docs focused and under roughly 200 lines.
- Use [Project Plan](../project-plan.md) as the index.
- Add detail to the most specific doc, not the index.
- Prefer links over duplicated content.
