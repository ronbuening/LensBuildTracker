# LensBuildTracker Setup And Bootstrap

This document records the setup steps for the initial .NET/Avalonia solution. The solution skeleton now exists, but these commands remain the bootstrap reference.

## Current Local Environment

Observed on 2026-06-03:

```text
.NET SDKs: 9.0.200, 10.0.300
Selected bootstrap SDK: .NET 10.0.300
Avalonia templates: installed
Repository: initial solution skeleton present
```

Recommended target framework for the first bootstrap:

```text
net10.0
```

If a future SDK is selected before implementation, update the `--framework` values below accordingly.

## Prerequisites

- macOS, Apple Silicon preferred.
- .NET SDK installed.
- Avalonia templates installed.
- Git installed.
- Node.js and npm available later for LensVisualizer validation.

Check installed SDKs:

```bash
dotnet --list-sdks
```

Check whether Avalonia templates are installed:

```bash
dotnet new list avalonia
```

Install Avalonia templates if missing:

```bash
dotnet new install Avalonia.Templates
```

## Initial Bootstrap Commands

Run from the repository root:

```bash
dotnet new sln -n LensBuildTracker

mkdir -p src tests

dotnet new classlib -n LensTracker.Core -o src/LensTracker.Core --framework net10.0
dotnet new classlib -n LensTracker.Store -o src/LensTracker.Store --framework net10.0
dotnet new classlib -n LensTracker.LensVisualizer -o src/LensTracker.LensVisualizer --framework net10.0
dotnet new console -n LensTracker.Cli -o src/LensTracker.Cli --framework net10.0
dotnet new avalonia.mvvm -n LensTracker.App -o src/LensTracker.App --framework net10.0
dotnet new xunit -n LensTracker.Tests -o tests/LensTracker.Tests --framework net10.0

dotnet sln add src/LensTracker.Core/LensTracker.Core.csproj
dotnet sln add src/LensTracker.Store/LensTracker.Store.csproj
dotnet sln add src/LensTracker.LensVisualizer/LensTracker.LensVisualizer.csproj
dotnet sln add src/LensTracker.Cli/LensTracker.Cli.csproj
dotnet sln add src/LensTracker.App/LensTracker.App.csproj
dotnet sln add tests/LensTracker.Tests/LensTracker.Tests.csproj

dotnet add src/LensTracker.Store/LensTracker.Store.csproj reference src/LensTracker.Core/LensTracker.Core.csproj
dotnet add src/LensTracker.LensVisualizer/LensTracker.LensVisualizer.csproj reference src/LensTracker.Core/LensTracker.Core.csproj
dotnet add src/LensTracker.Cli/LensTracker.Cli.csproj reference src/LensTracker.Core/LensTracker.Core.csproj
dotnet add src/LensTracker.Cli/LensTracker.Cli.csproj reference src/LensTracker.Store/LensTracker.Store.csproj
dotnet add src/LensTracker.Cli/LensTracker.Cli.csproj reference src/LensTracker.LensVisualizer/LensTracker.LensVisualizer.csproj
dotnet add src/LensTracker.App/LensTracker.App.csproj reference src/LensTracker.Core/LensTracker.Core.csproj
dotnet add src/LensTracker.App/LensTracker.App.csproj reference src/LensTracker.Store/LensTracker.Store.csproj
dotnet add src/LensTracker.App/LensTracker.App.csproj reference src/LensTracker.LensVisualizer/LensTracker.LensVisualizer.csproj
dotnet add tests/LensTracker.Tests/LensTracker.Tests.csproj reference src/LensTracker.Core/LensTracker.Core.csproj
dotnet add tests/LensTracker.Tests/LensTracker.Tests.csproj reference src/LensTracker.Store/LensTracker.Store.csproj
dotnet add tests/LensTracker.Tests/LensTracker.Tests.csproj reference src/LensTracker.LensVisualizer/LensTracker.LensVisualizer.csproj

dotnet add src/LensTracker.Store/LensTracker.Store.csproj package Microsoft.Data.Sqlite
dotnet add src/LensTracker.App/LensTracker.App.csproj package CommunityToolkit.Mvvm
dotnet add src/LensTracker.App/LensTracker.App.csproj package Avalonia.Controls.DataGrid
dotnet add tests/LensTracker.Tests/LensTracker.Tests.csproj package FluentAssertions

dotnet build
dotnet test
```

With the selected .NET 10 SDK, the solution file is `LensBuildTracker.slnx`.

## Suggested Shared Build Settings

Create `Directory.Build.props` after project creation:

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
    <AnalysisLevel>latest</AnalysisLevel>
  </PropertyGroup>
</Project>
```

`TreatWarningsAsErrors` can be changed to `true` once the generated Avalonia template output and dependency warnings are known.

## First Build Verification

After bootstrapping:

```bash
dotnet build -m:1
dotnet test
```

Expected result:

- All projects restore successfully.
- The solution builds.
- The initial test project passes.

Use `-m:1` for solution builds in sandboxed agent environments. The Avalonia app
project can hit MSBuild node scheduling issues when the solution is built with
the .NET CLI's default parallel project build behavior.

## CLI Diagnostic Runner

The CLI is planned before the full UI because it makes scanner and lifecycle work easy to verify.

Planned command shape:

```bash
dotnet run --project src/LensTracker.Cli -- scan <staging-folder>
```

Expected output shape:

```text
Lens name                  Stage                    Warnings  Next action
PanasonicG14mmf25II        TypeScriptDataPresent    1         Run LensVisualizer validation
US20130148006A1            PatentPdfPresent         1         Link PDF to analysis file
```

## Avalonia App Runner

Once the app project exists:

```bash
dotnet run --project src/LensTracker.App
```

## LensVisualizer Validation Policy

The tracker should discover scripts from the selected LensVisualizer repo before offering validation commands.

Examples of commands the tracker may offer when present:

```bash
npm run typecheck
npm run lint
npm run test
npm run build
npm run generate:metadata
```

Rules:

- Do not run `npm install`.
- Do not run `npm ci`.
- Do not modify the LensVisualizer repo.
- Store command, exit code, logs, and input fingerprints.
- Treat missing scripts as unavailable, not failed.

`npm install` or `npm ci` should require explicit user approval.

## macOS Local Publish

Later, after the app exists:

```bash
dotnet publish src/LensTracker.App -c Release -r osx-arm64 --self-contained true
```

Initial packaging target:

- Local `.app` bundle for Apple Silicon.

Out of scope until explicitly requested:

- Code signing.
- Notarization.
- Installer packaging.
