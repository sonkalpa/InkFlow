# InkFlow

**Natural writing. Digital freedom.**

InkFlow is a native Windows handwriting & note-taking app built for budget pen tablets
(Huion, XP-Pen, entry-level Wacom). Its single most important feature is a handwriting
engine with minimal pen-to-ink latency, smooth Bézier curves, and natural pressure response —
the writing feel of a premium iPad app on ordinary Windows hardware.

- Offline-first · local storage · no accounts · no subscriptions
- Vector ink (never flattened), pressure-sensitive brushes, eraser, undo/redo
- **Notebook library** with folders, favorites, search, multi-page notebooks
- **Paper templates**: blank, ruled, college ruled, graph, dot grid, Cornell, music, planner
- Tablet diagnostics with live pressure & report-rate meters
- Roadmap: PDF annotation → lasso/shapes → OCR & search

## Requirements

- Windows 10 (1903+) / 11, x64
- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (9.0.x)
- A pen tablet, touchscreen stylus, or just a mouse (fixed-width mode)

## Build & run

```powershell
cd InkFlow
dotnet build InkFlow.sln -c Release
dotnet run --project src/InkFlow.App -c Release
```

Run tests:

```powershell
dotnet test InkFlow.sln
```

## Using a tablet

1. Install the tablet driver as usual (Huion/XP-Pen driver only needs to provide a standard
   Windows HID pen — InkFlow uses Windows pointer APIs, no vendor SDK).
2. Launch InkFlow, open **☰ → Tablet diagnostics**.
3. Write a few strokes — check the **pressure meter** moves and the **report-rate meter**
   shows your tablet's Hz.
4. If lines feel too thin/thick, adjust brush **thickness** and the **pressure curve**.
5. No pressure pen? Toggle **Pressure → Off** for clean fixed-width ink.

## Project layout

```
InkFlow/
├── PRD.md  ARCHITECTURE.md  ROADMAP.md  TASKS.md   ← product & design docs
├── src/
│   ├── InkFlow.App/         WPF shell (window, toolbar, diagnostics UI)
│   ├── InkFlow.Core/        stroke model, geometry, math (no WPF)
│   ├── InkFlow.Input/       pointer pipeline, pressure, palm rejection
│   ├── InkFlow.Rendering/   live overlay + page bitmap cache
│   ├── InkFlow.Documents/   notebook/page model (Phase 2)
│   ├── InkFlow.PDF/         PDF import/export (Phase 3)
│   └── InkFlow.Storage/     SQLite + autosave (Phase 2)
├── tests/                   Input.Tests, Rendering.Tests, Storage.Tests
└── assets/
```

## Project documents

The project keeps the 15 planning and engineering documents from its checklist. These are
the canonical paths; the smaller `docs/PRD.md` links to the fuller root PRD, and
`docs/ARCHITECTURE.md` is the implementation-facing architecture record.

| # | Document | Purpose |
|---:|---|---|
| 1 | [PRD](docs/PRD.md) | Requirements and acceptance criteria |
| 2 | [Design](docs/DESIGN.md) | UI principles, theme tokens, and visual references |
| 3 | [Architecture](docs/ARCHITECTURE.md) | WPF app layers and data flow |
| 4 | [Database](docs/DATABASE.md) | Local SQLite schema and storage rules |
| 5 | [API](docs/API.md) | Desktop API boundary; confirms there is no HTTP API |
| 6 | [Agent instructions](AGENTS.md) | Project conventions and guardrails |
| 7 | [README](README.md) | Product overview and getting started |
| 8 | [Plan](docs/PLAN.md) | Current milestones and decisions |
| 9 | [Setup](docs/SETUP.md) | Prerequisites and local development |
| 10 | [Features](docs/FEATURE.md) | Feature index and acceptance status |
| 11 | [Authentication and security](docs/AUTHENTICATION.md) | Local-only trust model and security controls |
| 12 | [MCP](docs/MCP.md) | Agent-tool connections; none are configured |
| 13 | [Integrations](docs/INTEGRATIONS.md) | Runtime integrations; no remote services |
| 14 | [Testing](docs/TESTING.md) | Automated suites and hardware checks |
| 15 | [Debugging](docs/DEBUGGING.md) | Local diagnostics and troubleshooting |

## Design and media references

External references are optional research aids, not app dependencies. See
[DESIGN.md](docs/DESIGN.md) for what is useful for InkFlow and what stays out of the WPF
runtime. The source of truth for shipped styles remains the project's design tokens and
WPF theme files.

## Status

**Milestone 1 (core handwriting prototype)** — implemented and building; real-tablet
feel verification in progress. See `TASKS.md` and `ROADMAP.md`. Performance targets are
listed in `PRD.md §3` and are *not* claimed as achieved until measured (`TASKS.md 1.20`).

## License

InkFlow is released under the [MIT License](LICENSE). No proprietary dependencies are used.
