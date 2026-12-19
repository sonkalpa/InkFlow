# Features

> **Project:** InkFlow · **Status:** Living · **Updated:** 2026-12-19

Requirements and priorities are defined in [PRD.md](PRD.md); milestone sequencing is in
[PLAN.md](PLAN.md) and [`../TASKS.md`](../TASKS.md). This file is a concise feature index.
Hardware-dependent acceptance stays pending until checked on a real device.

## Index

| ID | Feature | Status | Source |
|---|---|---|---|
| F-001 | Handwriting input, brushes, smoothing, erasing, and undo/redo | Implemented; tablet feel verification pending | PRD FR-001–FR-007; `InkFlow.Core`, `InkFlow.Input`, `InkFlow.Rendering` |
| F-002 | Notebook library, pages, templates, folders, search, favorites, and trash | Implemented | `InkFlow.Documents`, `InkFlow.Storage`, `InkFlow.App` |
| F-003 | Local autosave, recovery, and user-controlled backups | Implemented | `InkFlow.Storage`; see [DATABASE.md](DATABASE.md) |
| F-004 | Light, dark, and system theme with Windows desktop workspace | Implemented; visual confirmation tracked in plan | [DESIGN.md](DESIGN.md), `InkFlow.App` |
| F-005 | PDF import, annotation, and export | Planned; not started | PRD §4.4; roadmap |
| F-006 | Tablet diagnostics for device, pressure, report rate, and persistent input tuning | Implemented; device-specific verification pending | `InkFlow.Input.DiagnosticsCollector`, `InkFlow.App`, `InkFlow.Storage.AppSettings` |

## Acceptance notes

- For F-001 and F-006, check pressure, palm behavior, device detection, and pen-to-ink feel
  using [TESTING.md](TESTING.md). Do not mark performance targets achieved without data.
- For F-002 and F-003, preserve vector stroke data and verify persistence after restart.
- For F-004, use theme resources in the app and keep this design brief in sync with the
  WPF implementation.
- F-005 requires a separate milestone and requirements review before implementation.
