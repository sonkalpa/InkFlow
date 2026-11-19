# InkFlow — Roadmap

Milestones are ordered by risk: the handwriting engine comes first and is hardened before
anything is built on top of it. Each milestone ends with a working build, tests passing,
and a commit+push.

---

## Phase 1 — Core handwriting prototype (current)

**Goal:** open the app, write with a budget tablet, and it feels instant and natural.

- [x] Project docs, repo, scaffold
- [ ] WPF application shell (window, canvas, minimal chrome)
- [ ] Pointer input pipeline: pen/mouse/touch, pressure & tilt extraction, palm rejection
- [ ] Variable-width pressure stroke geometry (outline polygon, tapered caps)
- [ ] Smoothing (Catmull-Rom → Bézier) + stabilizer
- [ ] Live stroke overlay rendering per packet
- [ ] Committed-stroke page cache (dirty-rect baking)
- [ ] Brushes: fine-tip, ballpoint, fountain, highlighter
- [ ] Eraser (stroke mode + pixel mode)
- [ ] Undo / redo command stack
- [ ] Toolbar: pen, eraser, color, thickness, undo/redo, clear page
- [ ] Tablet diagnostics panel: devices, pressure meter, report-rate meter, palm-rejection toggle
- [ ] Pressure curve settings (linear/gamma, min/max, pressure toggle)
- [ ] Autosave draft (file-based) + crash recovery prompt
- [ ] Unit tests: geometry, smoothing, pressure curve, codec, undo stack
- [ ] Performance instrumentation (packet stats, render stopwatch) + honest measurement notes

**Exit criteria:** PRD §7 success criteria verified; build + tests green; pushed to GitHub.

## Phase 2 — Notebook experience

- [x] SQLite storage (notebooks, pages, metadata), `.inkflow` document format v2
- [x] Library view: notebooks, folders, recents, favorites, search
- [x] Page management: add/duplicate/delete/reorder, templates (ruled/graph/dots/Cornell/music/planner)
- [x] Autosave, incremental saving, recovery, local backups (WAL)
- [ ] Thumbnails (deferred to M6)
- [ ] Continuous scroll + page navigation polish
- [ ] Custom page size/color UI

## Phase 2.5 — UI rebuild: icons, sidebar, settings, theming (current)

- [x] Lucide vector icon system (no icon fonts, no font-dependency; tooltips on icon-only controls)
- [x] Live Light/Dark/System theme with `{DynamicResource}` palette
- [x] Sidebar views: All / Recent / Favorites / Folders / Trash all functional + persisted
- [x] Soft delete (Trash) with restore and confirmed permanent delete
- [x] Settings page: appearance, editor, notebook, storage and about — real, persisted values
- [x] Settings persistence (atomic JSON, immediate write), slider track-click fix
- [x] Themed control templates + dialogs; app-wide crash logging
- [x] Full button audit + interactive verification; 76/76 tests, 0 warnings in Debug and Release

## Phase 3 — PDF annotation

- PDF import, PDFium rendering under the ink cache layer
- Write on PDFs with no live-writing regression on large files
- Insert blank pages, reorder/delete, export annotated PDF (PDFsharp), export page ranges

## Phase 4 — Advanced editing

- Lasso selection: move/resize/rotate/recolor/copy/paste/duplicate/delete
- Shape recognition (line, arrow, circle, rectangle, triangle) with hold-to-convert
- Text boxes, image insertion, zoom & pan polish, two-finger gestures

## Phase 5 — Premium UI & optimization

- Full floating toolbar, customizable, dark/light theme, animations, keyboard shortcuts
- Distraction-free mode, UI scaling
- Performance profiling harness (30-min writing soak, 5k-stroke page, zoom-while-writing,
  rapid undo/redo, continuous erase) + published numbers per hardware tier
- Tablet compatibility matrix: Huion, XP-Pen, Wacom, touch, mouse

## Phase 6 — Advanced productivity

- Handwriting OCR (Windows Ink analyzer) + handwriting-to-text conversion + search
- Bookmarks, tags, image/PNG/JPEG/SVG export
- Voice recording module (optional), backup/restore wizard
