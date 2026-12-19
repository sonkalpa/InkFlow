# Debugging

> **Project:** InkFlow · **Status:** Active · **Updated:** 2026-12-19

## Workflow

1. Reproduce with a small notebook or input sequence and record the Windows/device details.
2. Identify the layer: WPF app, input, core stroke processing, rendering, documents, or storage.
3. Inspect the relevant state with the Visual Studio debugger or reproduce with a focused test.
4. Change one cause at a time; add a regression test for deterministic failures.
5. Update the matching project document when behavior or a known limitation changes.

## Tools and signals

| Need | Where |
|---|---|
| Build and test output | `dotnet build InkFlow.sln` and `dotnet test InkFlow.sln` in a Windows terminal |
| WPF breakpoints and exceptions | Visual Studio debugger |
| Pen device, pressure, and report rate | In-app **Tablet diagnostics** window; `src/InkFlow.Input/DiagnosticsCollector.cs` |
| Live ink/rendering path | `src/InkFlow.Rendering/InkSurface.cs` and `src/InkFlow.App` |
| Notebook database | Settings → Storage → Open folder; default path is `%LOCALAPPDATA%\InkFlow\notebooks.db` |
| Storage behavior | `src/InkFlow.Storage/NotebookStore.cs` and `tests/Storage.Tests` |

InkFlow does not currently document a hosted error tracker, remote telemetry, or central log
service. Do not put notebook contents or private data in issue reports.

## Common symptoms

| Symptom | First checks |
|---|---|
| Pen does not appear | Confirm the device driver works in Windows, open Tablet diagnostics, compare with mouse input, and capture device/OS details. |
| Pressure stays constant | Check whether the device reports pressure and verify the pressure toggle/curve settings. |
| Ink trails or appears late | Reproduce with the diagnostics panel; record device report rate and hardware. Do not infer latency without measurement. |
| Page or notebook is missing | Check selected folder, Trash, and library path before changing files; back up the library first. |
| Library fails to open | Preserve the original database, note the exception, and inspect with a copy. Do not delete the user's data as a first step. |
| Theme looks inconsistent | Check token references in `docs/DESIGN.md`, `src/InkFlow.App/App.xaml`, and `ThemeManager.cs`. |

## Known limitations

Performance targets remain unverified until measured on real hardware. Device-specific input
behavior may depend on Windows and the manufacturer's driver. See [TESTING.md](TESTING.md)
for the manual checklist and [PRD.md](PRD.md) for target metrics.
