# InkFlow — Tasks

Status: ☐ todo · 🔄 in progress · ✅ done · 🚫 dropped

## M1 — Core handwriting prototype

| # | Task | Status | Notes |
|---|------|--------|-------|
| 1.1 | Solution scaffold (7 src + 3 test projects) | ✅ | `InkFlow.sln` |
| 1.2 | Core: StrokePoint/Stroke/Brush model | ✅ | |
| 1.3 | Core: Catmull-Rom → Bézier smoothing | ✅ | |
| 1.4 | Core: stroke outline geometry (variable width, tapered caps) | ✅ | |
| 1.5 | Core: pressure curve mapping (linear/gamma, min/max clamp) | ✅ | |
| 1.6 | Core: binary stroke codec + round-trip test | ✅ | |
| 1.7 | Input: PointerInputSource abstraction (pen/mouse/touch) | ✅ | |
| 1.8 | Input: palm rejection + pen-in-range tracking | ✅ | |
| 1.9 | Input: diagnostics taps (Hz meter, pressure plot data) | ✅ | |
| 1.10 | Rendering: live-stroke DrawingVisual overlay | ✅ | |
| 1.11 | Rendering: committed stroke = one retained DrawingVisual (O(1) commit) | ✅ | |
| 1.12 | Rendering: stroke eraser + pixel eraser | ✅ | |
| 1.13 | App: shell window, canvas, minimal toolbar | ✅ | |
| 1.14 | App: undo/redo command stack | ✅ | |
| 1.15 | App: tablet diagnostics panel UI | ✅ | |
| 1.16 | App: autosave draft + recovery prompt | ✅ | |
| 1.17 | Tests: geometry, smoothing, pressure, codec, undo, eraser | ✅ | |
| 1.18 | Build green + test suite green | ✅ | 34/34 tests pass |
| 1.19 | Manual verification on real tablet (user) | 🔄 | App running on user's desktop now |
| 1.20 | Publish measured performance numbers | ☐ | after 1.19 |

## M2 — Notebook experience

| # | Task | Status | Notes |
|---|------|--------|-------|
| 2.1 | SQLite schema + Storage project API | ✅ | `NotebookStore` (Microsoft.Data.Sqlite, WAL); notebooks + pages tables, blobs stored in DB for atomic metadata+ink commits |
| 2.2 | Notebook/page model + document format v2 | ✅ | `Notebook`/`Page`/`PageSize`/`PageTemplate` in Documents; `PageCodec` v2 wraps stroke codec v1; 16 storage tests green (60 total) |
| 2.3 | Library UI (list, folders, recents, search) | ✅ | Library view with notebook cards, create/rename/delete/favorite, search; folders via "/" path convention |
| 2.4 | Page templates renderer | ✅ | 8 templates rendered in `InkSurface.DrawBackground` (Ruled, CollegeRuled, Graph, DotGrid, Cornell, Music, Planner, Blank) |
| 2.5 | Autosave + recovery + local backup | ✅ | 300 ms debounced save to SQLite; force-save on close/page switch; WAL crash safety; draft migration on first run |
| 2.6 | Page management UI (prev/next, new, delete, template picker) | ✅ | Toolbar buttons + PageUp/PageDown/Ctrl+N; template ComboBox |
| 2.7 | Notebook workspace (open notebook, load pages) | ✅ | Library ↔ workspace view swap; page switching preserves ink |

## M3 — UI rebuild: icons, sidebar, settings, theming

| # | Task | Status | Notes |
|---|------|--------|-------|
| 3.1 | Root-cause icon failure (glyph tofu) | ✅ | Implicit `TextBlock` style overrode `FontFamily` on icon text runs; icon fonts abandoned entirely |
| 3.2 | Lucide vector icon system (`Controls/Icon.cs`, `Themes/Icons.xaml`) | ✅ | 24×24 embedded `Geometry`, theme-independent, no font dependency; tooltips on all icon-only buttons |
| 3.3 | Live theming (`ThemeManager` + `{DynamicResource}` palette) | ✅ | Light/Dark/System; System follows registry `AppsUseLightTheme` polled every 10 s |
| 3.4 | Sidebar views functional (All/Recent/Favorites/Folders/Trash) | ✅ | Real activity timestamps for Recent, live + persisted; soft delete via `deleted_utc`; trash restore/purge with confirmation; folder create/rename/delete/move |
| 3.5 | Settings page (Appearance / Pen / Notebooks / Storage / About) | ✅ | Every control writes `settings.json` atomically and immediately; verified per-control |
| 3.6 | Settings persistence bug (slider track click) | ✅ | `PenThicknessSlider_ValueChanged` now calls `PersistSettings()` |
| 3.7 | Themed control templates (ComboBox/Slider/CheckBox/Menu/ContextMenu) | ✅ | Stock chrome replaced in `App.xaml` |
| 3.8 | Themed dialogs (`Dialogs.cs`) + crash log (`crash.log`) | ✅ | `MessageBox.Show` call sites replaced |
| 3.9 | Verification: interactive pass (sidebar, search, keyboard, settings, favorites, trash) | ✅ | Real clicks + UIA; 76/76 tests; Debug+Release 0 warnings/0 errors |
| 3.10 | Persist tablet pressure, curve, stabilization, and palm-rejection settings | ✅ | Diagnostics changes are saved to `settings.json` and restored on startup |

*(M4+ task tables are created at the start of each milestone.)*

---

## Manual test checklist (real hardware — cannot be automated)

- [ ] Pen writes on canvas with correct position mapping
- [ ] Pressure varies line width visibly (soft press vs firm press)
- [ ] No perceptible lag writing fast spirals and slow print
- [ ] **No flicker/gaps while writing** (fixed: RenderOpen-clear bug, 4557ea2)
- [ ] **Overlapping strokes/retraces keep all ink** (fixed: even-odd fill rule, 3a88c08)
- [ ] **Ink persists on pen-up and across app restarts** (fixed: per-stroke visuals + instant save, 2a33892/2789199)
- [ ] Palm resting on tablet does not draw ink while pen in range
- [ ] Eraser button on pen (if present) activates eraser
- [ ] Report-rate meter shows stable Hz matching driver settings
- [ ] Pressure curve, limits, stabilizer, and palm-rejection choices survive app restart
- [ ] Mouse mode still produces clean fixed-width ink
- [ ] Undo/redo feels instant after hundreds of strokes
