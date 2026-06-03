# LensBuildTracker Project Plan

LensBuildTracker is a Mac-first desktop utility for tracking lens patent files through the LensVisualizer deployment pipeline.

The first useful version should answer:

> For each lens, what files exist, what stage is it in, what is missing, what is inconsistent, and is it safe to deploy?

Use this file as an index. For implementation work, read only the topic docs relevant to the task.

## Current Status

The repository has the solution skeleton plus the first Core behavior:

- `LensBuildTracker.slnx`
- Shared build and editor settings
- Project folders under `src/`
- Test project and deterministic scanner fixtures under `tests/`
- Planning docs under `docs/`

`LensTracker.Core` now contains domain records/enums, file classification, lens key normalization, conservative patent reference extraction, recursive staging folder scanning, and lifecycle inference through `TypeScriptDataPresent`.

The approved direction remains C#, Avalonia, SQLite, and a clean separation between scanning/domain logic, persistence, LensVisualizer integration, and UI. `LensTracker.Store`, `LensTracker.LensVisualizer`, `LensTracker.Cli`, and `LensTracker.App` are still scaffold-level beyond project references/templates.

The solution uses the installed `.NET 10.0.300` SDK and `net10.0` target framework. Current verification is `dotnet build` and `dotnet test`.

## Topic Docs

| Topic | Read when |
| --- | --- |
| [Architecture](plan/architecture.md) | Creating projects, changing dependencies, or deciding where code belongs. |
| [Lifecycle Model](plan/lifecycle.md) | Working on stage inference, readiness, warnings, or deployment safety. |
| [File Matching And Normalization](plan/file-matching-and-normalization.md) | Implementing scanning, patent extraction, lens keys, or grouping. |
| [Domain Model](plan/domain-model.md) | Adding or changing C# records, enums, or status objects. |
| [SQLite Persistence](plan/sqlite-persistence.md) | Adding migrations, repositories, settings, or stored scan state. |
| [LensVisualizer Integration](plan/lensvisualizer-integration.md) | Detecting the external repo, npm scripts, Git status, or deployment targets. |
| [UI And MVP Scope](plan/ui-and-mvp.md) | Building Avalonia screens, filters, details, or deciding MVP boundaries. |
| [Risks And Edge Cases](plan/risks-and-edge-cases.md) | Handling ambiguous files, stale data, dirty repos, or filesystem issues. |
| [Testing Strategy](plan/testing-strategy.md) | Adding tests or fixtures. |
| [Implementation Phases](plan/implementation-phases.md) | Planning milestones or selecting the next task. |
| [Development Standards](plan/development-standards.md) | Checking project conventions before implementation. |
| [First GitHub Issues](plan/github-issues.md) | Creating issue tickets or slicing the backlog. |
| [Setup And Bootstrap](setup.md) | Creating the solution, installing templates, or running first commands. |

## Working Rule For Agents

Prefer progressive disclosure:

- Start from this index.
- Open only the relevant topic docs.
- Prefer pointers to duplicated content.
- Keep new docs focused and under roughly 200 lines.
- Put commands and setup details in [Setup And Bootstrap](setup.md).

## Open Questions

No question blocks Phase 3.

Before LensVisualizer integration work:

- What is the local path to the LensVisualizer checkout?
