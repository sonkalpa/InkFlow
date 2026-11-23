# InkFlow — System Architecture

**Version:** 0.1 (Milestone 1)
**Status:** Living document — updated when the design changes.

---

## 1. Overview

InkFlow is a native Windows (WPF, .NET 9) handwriting application built around a dedicated
ink engine. The engine is deliberately separated from the UI so it can be optimized, profiled
and unit-tested independently, and — if profiling ever demands it — replaced at its seams
with a native Direct2D renderer without touching UI or document code.

```
┌──────────────────────────────────────────────────────────────┐
│  InkFlow.App            (WPF shell, toolbar, dialogs)        │
├──────────────────────────────────────────────────────────────┤
│  InkFlow.Input          (pointer/stylus, pressure, palm      │
│                          rejection, calibration)              │
├───────────────────────────────┬──────────────────────────────┤
│  InkFlow.Rendering            │  InkFlow.Documents           │
│  (live overlay, page cache,   │  (notebook/page model,       │
│   rasterizer, brushes)        │   templates, serialization)  │
├───────────────────────────────┴──────────────────────────────┤
│  InkFlow.Core     (stroke model, geometry, math — no WPF)    │
├──────────────────────────────────────────────────────────────┤
│  InkFlow.Storage (SQLite, autosave)  │  InkFlow.PDF (Phase 3)│
└──────────────────────────────────────────────────────────────┘
```

Dependency rule: arrows point inward/downward. `Core` depends on nothing (pure C#).
`Rendering` depends on `Core`. `App` depends on all; nothing depends on `App`.

## 2. Handwriting pipeline (the critical path)

The path from pen packet to visible ink is the single most important code path in the
product. Every design decision was made to keep it short and allocation-free.

### 2.1 Input (InkFlow.Input)

- WPF delivers **raw stylus/pointer packets** via `StylusDown/StylusMove/StylusUp` on the
  capture element — these are backed by `WM_POINTER` and carry X, Y, **pressure**, tilt,
  and device id per packet, at the tablet's native report rate.
- `PointerInputSource` (interface) abstracts: pen, mouse (synthetic full pressure), touch
  (used for panning only when pen is absent).
- **Palm rejection:** when a pen is in range (`StylusInAirMove`/`InRange`), all touch input
  is ignored until the pen leaves range. Mouse input is ignored while a pen is active.
- Packet batching: WPF may coalesce; we process every packet in the batch in order.
- Per-packet state machine: `Idle → InRange → Down → Drawing → Up → InRange → Idle`.
- Diagnostics taps (report intervals → Hz meter, pressure histogram) subscribe to the same
  stream without affecting the hot path.

### 2.2 Stroke construction (InkFlow.Core)

- Every packet becomes a `StrokePoint { X, Y, Pressure, TiltX, TiltY, Timestamp }` appended
  to the active `Stroke` (plain array-backed list, no LINQ on the hot path).
- **Stabilizer:** light exponential smoothing toward the raw point (`P' = P + (raw − P) · k`,
  `k ≈ 0.5–0.8` user-tunable). This removes hand jitter without introducing perceivable lag.
- **Smoothing:** on render, points are converted Catmull-Rom → quadratic Béziers
  (`Q = (Pᵢ + Pᵢ₊₁)/2` off-curve control points), producing C¹-continuous curves through the
  sampled points — smooth without lagging behind the pen.
- **Pressure curve:** raw pressure → user curve (identity or γ) → min/max clamp →
  brush response. Applied per point at construction time.

### 2.3 Geometry (variable-width outline)

- The stroke is **not** a fixed-width polyline. It is converted to a filled **outline
  polygon**: each point gets a disc radius from pressure × brush width; consecutive discs
  are connected into tangent quads, producing the classic calligraphic taper.
- Cap/join handling: round caps at both ends, round joins between segments (single polygon,
  no per-segment strokes).

### 2.4 Live rendering (InkFlow.Rendering)

- The in-progress stroke lives on one `DrawingVisual` (the "live layer"). On each packet we
  re-open the drawing context and re-issue **only the active stroke's geometry** (append-only
  as long as the new packet doesn't invalidate earlier segments — typically it does not, so
  the incremental path issues just the newest segment).
- WPF's retained-mode composition thread (milcore) rasterizes anti-aliased geometry
  independently of the UI thread, so input processing and rendering overlap naturally.
- A 1-segment dead-reckoning **prediction** (extend last direction) can be drawn on a
  separate underlay and replaced by the real segment on the next packet, hiding one frame
  of pipeline latency.

### 2.5 Committed strokes (retained stroke visuals)

- On pen-up, the finished stroke becomes **one retained `DrawingVisual`** in a
  `VisualCollection`-backed stroke layer (`VisualLayer : FrameworkElement`).
  Committing is O(1): build the frozen `StreamGeometry`, open the visual, done.
- The live overlay is cleared. **No bitmap bake step** — the earlier
  `RenderTargetBitmap` → `WriteableBitmap` dirty-rect approach was replaced after
  it silently produced empty bitmaps on real hardware (live ink visible, ink gone
  on pen-up) while passing headless tests. The retained-visual path is the same
  rendering path the live stroke already uses, so what you see while writing is
  exactly what gets kept.
- Undo/redo, erase, and clear just add/remove visuals from the layer; vector
  strokes are never thrown away.
- 10,000 committed strokes = 10,000 retained visuals; WPF's retained-mode
  composition handles this with per-visual transform-free rendering. If a future
  profiling pass shows degradation at very large counts, a tile-based visual
  grouping can be added without changing the commit path.

## 3. Rendering layers (z-order)

1. `DrawingVisual` page background (template texture, Phase 2).
2. `VisualLayer` of committed stroke visuals (one per stroke).
3. Live stroke overlay (`DrawingVisual`, redrawn per packet).
4. Cursor/hover layer (pen position dot, Phase 1 minimal).
5. Toolbar/UI (WPF chrome above the canvas).

## 4. Data model (v0.1)

```csharp
class StrokePoint { double X, Y; double Pressure; float TiltX, TiltY; long TimestampUs; }
class Stroke      { StrokeId Id; BrushId Brush; Color32 Color; double BaseWidth;
                    double Opacity; List<StrokePoint> Points; Rect Bounds; }
class Page        { PageId Id; Size Size; TemplateKind Template; List<Stroke> Strokes; }
class Notebook    { NotebookId Id; string Title; List<Page> Pages; }   // Phase 2
```

- Serialization v2: compact binary (little-endian) via `Core/Serialization/StrokeCodec`
  (~10 bytes/point, doubles truncated to float + pressure to byte); pages wrapped by
  `Documents/Serialization/PageCodec` ("INK2": page metadata + stroke payload).
  SQLite (Phase 2) stores metadata **and** page blobs in one database file.

## 5. Storage (M2: `NotebookStore`, SQLite)

- SQLite via `Microsoft.Data.Sqlite` (free, MIT) — metadata **and** page blobs in one
  database file (`%LOCALAPPDATA%\InkFlow\notebooks.db`): metadata + ink commit atomically,
  backup = single file copy. WAL journal mode so library reads never block the autosave
  writer; `synchronous=FULL` closes the power-loss corruption window.
- Page blobs are the compact v2 format (`PageCodec`); corrupt blobs drop the page's ink
  on load (data loss beats a crash).
- Autosave hot path: `SavePageStrokes` rewrites only the blob + count in one UPDATE.
- M1's file drafts (`DraftStore`) remain for the legacy single-canvas draft/recovery path;
  M2 migration moves that draft into a real notebook.

## 6. PDF layer (Phase 3, planned)

- **Render:** `PdfiumViewer`-style approach using the free **PDFium** build via
  `bblanchen/PDFium` NuGet (Apache 2.0) — renders page bitmaps that sit under the ink cache
  layer. Annotated export: **PDFsharp / QuestPDF** (MIT) writing ink bitmaps + original page.
- Decision deferred to Phase 3 with a spike; both are free and local.

## 7. Technology choices and trade-offs

| Decision | Choice | Rationale | Trade-off accepted |
|---|---|---|---|
| UI framework | WPF / .NET 9 | Mature stylus pipeline (`WM_POINTER`), retained-mode render thread, installed SDK | Windows-only, slightly dated look — mitigated with custom chrome |
| Live ink rendering | WPF `DrawingVisual` | Composition-thread rendering, no per-frame allocations on UI thread | Not GPU-vertex-based; if profiling shows a ceiling, swap in D2D via `D3DImage` behind the same `IRenderer` |
| Committed ink | `WriteableBitmap` dirty-rect cache | O(bbox) per commit; page-cost constant | Pixel erase needs cache access — handled in `PageCacheRenderer` |
| Ink format | Custom binary codec | 10 B/point, fast, versioned | Not human-readable — compensated by exporter tools |
| Database | SQLite (MIT) | Local, fast, ubiquitous | None significant |
| PDF | PDFium + PDFsharp (Apache/MIT) | Free, local, high fidelity | Larger dependency footprint (Phase 3) |

## 8. Testing strategy

- `InkFlow.Core` and `InkFlow.Input` are UI-free → xUnit geometry/math/codec tests run fast.
- Rendering correctness: geometry generation (outline width, taper, caps) asserted
  numerically; pixel-level smoke tests write to a software raster target.
- Performance: a dedicated `InkFlow.Bench` harness (Phase 5) measures packet→geometry time,
  commit time, and memory under synthetic load; results recorded in `TASKS.md` per machine.
- Manual matrix (user, real hardware): Huion/XP-Pen pressure feel, report rate, palm
  rejection — cannot be automated, tracked as checklist in TASKS.md.

## 9. Known limitations / open questions

- WPF stylus pipeline caps at the tablet driver's report rate; low-end 133 Hz Huion pens
  will feel slightly less "attached" than 266 Hz ones. Mitigations: prediction, stabilizer
  tuning. *Measured numbers to be filled in from real hardware.*
- `RenderTargetBitmap` commit cost is O(bbox × DPI); very high DPI + huge brush may need
  manual rasterization. To be measured.
- Windows Ink *platform* overlays (InkCanvas) are deliberately NOT used — they add their
  own latency and ownership model. We consume raw pointer data only.

## 12. Notebook library & page management (Phase 2)

- `NotebookStore` (SQLite, WAL) holds notebook metadata + page blobs (v2 codec).
- Library view lists notebooks; folders are "/"-separated paths; favorites, search.
- Workspace view: page navigation, add/duplicate/delete page, template picker, full-screen not yet.
- Autosave: 300 ms debounced `SavePageStrokes` on edit; force-save on page switch/close.
- Templates rendered in `InkSurface.DrawBackground` (background visual only).

## 13. UI layer (Phase 2.5 rebuild)

- **Icons** — `Controls/Icon.cs` renders embedded Lucide 24×24 `Geometry` (from `Themes/Icons.xaml`)
  inside a `FrameworkElement`; no icon font, no `FontFamily` dependency, so no XAML style can ever
  turn glyphs into tofu. Icon-only controls carry `ToolTip` + automation names.
- **Theming** — `ThemeManager.Apply("Light"|"Dark"|"System")` swaps frozen palette brushes in
  `Application.Resources`; all UI references use `{DynamicResource}` so the swap repaints live.
  "System" re-reads the registry `AppsUseLightTheme` value on a 10 s timer.
- **Settings** — `AppSettings` (JSON, `%LOCALAPPDATA%\InkFlow\settings.json`) written atomically by
  `PersistSettings()` from every settings handler (immediate, not on close). Covers theme, default
  tool/colour/thickness/highlighter, page template + size, default folder, restore-last-notebook.
- **Trash & folders** — soft delete (`deleted_utc` on `notebooks`), `last_opened_utc` for Recent,
  `folders` table; additive `ALTER TABLE` migrations keep existing databases valid.
  `DeleteNotebook` (hard) remains for tests; UI uses `TrashNotebook` / `PurgeNotebook`.
- **Dialogs** — `Dialogs.cs` builds themed modal windows programmatically (confirm has optional
  `okText`); replaces `MessageBox.Show`. App-wide unhandled-exception log: `crash.log`.
- **Page viewport** — the workspace grid is `Auto / * / Auto` (toolbar / page / status bar).
  The sheet keeps its stored logical size and a `Viewbox` scales it `Uniform` into the
  remaining area, top-aligned, so resize and snap can never crop the page or move ink.
  `PageGeometry` grows the paper (never the strokes) when an old full-bleed page holds ink
  outside its stored size; captured pointer input is clamped to the sheet edge.
