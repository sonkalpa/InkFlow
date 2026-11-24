# InkFlow

**Natural writing. Digital freedom.**

InkFlow is a native Windows handwriting & note-taking app built for budget pen tablets
(Huion, XP-Pen, entry-level Wacom). Its single most important feature is a handwriting
engine with minimal pen-to-ink latency, smooth Bézier curves, and natural pressure response.

- Offline-first · local storage · no accounts · no subscriptions
- Vector ink (never flattened), pressure-sensitive brushes, eraser, undo/redo
- Tablet diagnostics with live pressure & report-rate meters
- Roadmap: notebooks → PDF annotation → lasso/shapes → OCR & search

## Status

**Milestone 1 (core handwriting prototype)** — in progress. See [`InkFlow/TASKS.md`](InkFlow/TASKS.md)
and [`InkFlow/ROADMAP.md`](InkFlow/ROADMAP.md).

## Documentation

All product, architecture, and milestone docs live in [`InkFlow/`](InkFlow/):

- [`InkFlow/PRD.md`](InkFlow/PRD.md) — product requirements & performance targets
- [`InkFlow/ARCHITECTURE.md`](InkFlow/ARCHITECTURE.md) — rendering & data architecture
- [`InkFlow/ROADMAP.md`](InkFlow/ROADMAP.md) — milestone plan
- [`InkFlow/TASKS.md`](InkFlow/TASKS.md) — task checklist
- [`InkFlow/README.md`](InkFlow/README.md) — build & run instructions

## Quick start

```powershell
cd InkFlow
dotnet build InkFlow.sln -c Release
dotnet run --project src/InkFlow.App -c Release
```

Or double-click [`run.bat`](run.bat) at the repo root. It always builds and launches
the current **Release** build; it never opens an old Debug binary.

## License

InkFlow is released under the [MIT License](LICENSE). No proprietary dependencies are used.
