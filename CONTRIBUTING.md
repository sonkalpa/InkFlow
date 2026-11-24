# Contributing to InkFlow

Thank you for your interest in contributing. InkFlow is a solo project that welcomes
well-scoped contributions, especially around performance measurement, tablet
compatibility, and accessibility.

## Getting started

1. Fork the repository and clone your fork.
2. Install the [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0).
3. Build and run:

   ```powershell
   cd InkFlow
   dotnet build InkFlow.sln -c Release
   dotnet run --project src/InkFlow.App -c Release
   ```

4. Run the tests:

   ```powershell
   dotnet test InkFlow.sln
   ```

## Guidelines

- **Match the existing style.** C# with the project's conventions; no new paid
  dependencies. Zero paid dependencies is a hard requirement.
- **Performance claims require measurement.** Never claim a performance target is met
  without numbers. `TASKS.md 1.20` tracks this.
- **Tests are mandatory** for engine, input, and rendering changes. Add or update tests
  in `tests/`.
- **Keep commits focused.** One logical change per commit with a descriptive message.
- **Update docs** (`PRD.md`, `ARCHITECTURE.md`, `ROADMAP.md`, `TASKS.md`) when a
  milestone task completes.

## Pull requests

- Open against `main`.
- Fill out the PR template.
- Ensure `dotnet build` and `dotnet test` pass locally.

## Reporting bugs

Use the [bug report template](.github/ISSUE_TEMPLATE/bug_report.yml). Include tablet
model, driver version, report rate (from the diagnostics window), and a screen
recording if possible.
