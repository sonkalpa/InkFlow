# Architecture

> **Project:** InkFlow · **Status:** Active · **Updated:** 2026-12-19

## Overview

InkFlow is a native Windows desktop notebook built with C# 13, .NET 9, and WPF. Pen input
is processed locally, converted into editable vector strokes, rendered on a WPF canvas, and
saved with notebook metadata in a local SQLite database. The app has no account service,
backend, or network dependency. The fuller product architecture and design rationale are in
[`../ARCHITECTURE.md`](../ARCHITECTURE.md); this file records the current implementation map.

```mermaid
flowchart LR
  Pen[Windows pen / mouse] --> Input[InkFlow.Input]
  Input --> Core[InkFlow.Core]
  Core --> Render[InkFlow.Rendering]
  Render --> UI[InkFlow.App · WPF]
  UI --> Docs[InkFlow.Documents]
  Docs --> Storage[InkFlow.Storage · SQLite]
  Storage --> Disk[(Local app data)]
```

## Stack and components

| Component | Responsibility | Data boundary |
|---|---|---|
| `src/InkFlow.App` | WPF shell, canvas workspace, settings, themes, and commands | Windows UI only |
| `src/InkFlow.Input` | Windows stylus/pointer input, device diagnostics, and pressure | Input packets stay local |
| `src/InkFlow.Core` | Stroke model, smoothing, pressure curves, and brush behavior | UI-independent domain logic |
| `src/InkFlow.Rendering` | Live ink surface, stroke rendering, and page drawing | In-memory rendering state |
| `src/InkFlow.Documents` | Notebook, page, and vector stroke document models | Editable document data |
| `src/InkFlow.Storage` | Notebook metadata, page serialization, settings, and backups | Local files under the user profile |
| `src/InkFlow.PDF` | PDF feature boundary | Planned; see PRD/roadmap |

## Data flow

1. Windows supplies pointer or stylus packets to the input layer.
2. The app converts packets into stroke points and applies pressure and smoothing rules in
   the core layer.
3. Rendering displays the active stroke and then redraws committed document content.
4. Document changes are serialized by the storage layer to the local library database.
5. On restart, the document and vector strokes are loaded from that same local library.

## Environments and trust

| Environment | Purpose | Data |
|---|---|---|
| Developer workstation | Build, run, and debug the Windows app | Local test notebooks |
| User installation | Offline note-taking | User's local notebooks and settings |

There are no staging or production servers. InkFlow has no user authentication or remote
authorization model; see [AUTHENTICATION.md](AUTHENTICATION.md). Storage is local-first;
see [DATABASE.md](DATABASE.md). External design and media tools are not runtime services;
see [DESIGN.md](DESIGN.md).

## Performance and reliability

Performance goals are recorded in [`PRD.md`](PRD.md) and remain targets until measured on
hardware. Input diagnostics are available in the app. SQLite uses WAL mode and full
synchronous writes; users can create local backups from Settings. Do not claim latency,
frame-rate, or startup targets are met without measurements.

## Decisions

| Decision | Reason |
|---|---|
| Native WPF desktop application | Direct Windows pen input and a Windows-first experience |
| No vendor tablet SDK | Use Windows pointer APIs and avoid manufacturer lock-in |
| Local SQLite and vector stroke data | Offline use and editable notes without a hosted account |
| No web frontend dependencies | React-oriented resources may inform visual research, but the app UI is WPF |
