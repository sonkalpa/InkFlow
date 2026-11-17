# InkFlow — Product Requirements Document

**Tagline:** Natural writing. Digital freedom.
**Version:** 0.1 (Milestone 1 draft)
**Status:** Living document — updated at the end of every milestone.

---

## 1. Vision

InkFlow is a native Windows handwriting and note-taking application that gives users of
**budget graphics tablets** (Huion, XP-Pen, entry-level Wacom) a writing experience that feels
like a premium iPad app: instantaneous ink, smooth curves, natural pressure response, and a
clean distraction-free interface.

InkFlow is **not** a PDF annotator with extras. It is a complete digital notebook whose heart is
a dedicated handwriting engine. PDF annotation is one feature of the notebook, not the product.

### Core philosophy

- Writing must feel instantaneous — no perceptible gap between pen and ink.
- Ink must follow the pen naturally: smooth curves, no jagged edges, no rubber-band feel.
- Pressure must be optional excellence: great *with* a pressure pen, still excellent *without*.
- Affordable hardware receives first-class performance, not a degraded mode.
- Offline-first. Local-first. No accounts, no subscriptions, no mandatory cloud.
- Minimal, beautiful UI. The canvas gets maximum space.

## 2. Target platform and hardware

- **OS:** Windows 10 (1903+) and Windows 11, x64.
- **Input devices:** Huion, XP-Pen, Wacom and other HID pen tablets; Windows touchscreen +
  stylus devices; mouse fallback.
- **Constraint:** no dependence on any manufacturer SDK. All input through Windows-native
  pointer APIs (`WM_POINTER` / WPF stylus events, pressure, tilt, in-range).

## 3. Performance requirements (targets — to be validated, never assumed)

These are **targets**. A target is only reported as achieved after measurement on real
hardware (see §10). Until then the roadmap tracks them as *unverified*.

| Metric | Target |
|---|---|
| Rendered frame rate | Match display refresh where hardware allows; ≥ 60 FPS during continuous writing on modest hardware |
| Perceived pen-to-ink latency | No visible lag for normal handwriting speed; live stroke updated per pen packet |
| Stroke latency budget | Packet → rendered ink ≤ 2 display frames on desktop-class GPU |
| Long documents | 5,000+ committed strokes on one page with no degradation of live writing (baked page cache) |
| CPU during idle hovering | Near zero; no render work when pen is not producing ink |
| Startup | < 2 s to writable canvas |

Hardware-dependent limits (e.g. low report-rate tablets) are documented in
`ARCHITECTURE.md §9` as they are measured.

## 4. Feature requirements

### 4.1 Handwriting engine (M1 — highest priority)

- Pressure-sensitive variable-width strokes (width follows pressure).
- Pressure-based opacity for suitable brushes (fountain, pencil).
- Adjustable pressure response: linear / gamma curve, min & max pressure clamp, live test meter.
- Toggle: pressure-sensitive vs fixed-width writing (essential for non-pressure tablets and mice).
- Smoothing: Bézier curve conversion + light stroke stabilization, tunable; never so much that
  ink feels detached from the pen.
- Real-time rendering: live stroke overlay updated per packet; completed strokes baked into a
  page cache with dirty-rectangle updates only.
- Brushes (M1 subset: fine-tip pen, ballpoint, fountain, highlighter; full set by Phase 5):
  fine-tip, ballpoint, fountain, pencil, highlighter, brush pen, marker, eraser — each with
  thickness, color, opacity, pressure sensitivity, smoothing, texture where appropriate.
- Eraser: stroke eraser (removes whole strokes) and pixel eraser (partial erase).
- Undo / redo of stroke, erase and clear operations.

### 4.2 Tablet support (M1 diagnostics panel; full settings panel by Phase 5)

- Device detection and listing (pen, touch, mouse).
- Live pressure readout and plot for pen testing.
- Report-rate (Hz) readout during writing.
- Palm rejection (touch filtered while pen is in range).
- Input source selection (ignore touch / allow touch).
- Pen hover visualization where supported.

### 4.3 Notebook and document system (Phase 2)

Create/rename/duplicate/delete notebooks and folders; unlimited pages; drag-and-drop ordering;
autosave; search; recents; favorites; page thumbnails. Page templates: blank, ruled, college,
graph, dot grid, Cornell, music, planner, custom backgrounds, custom page size and color.
Continuous scroll and single-page navigation.

### 4.4 PDF import and annotation (Phase 3)

Import PDFs, write on pages, highlight/underline/circle, insert blank pages, reorder/delete
pages, export annotated PDFs, preserve original quality, export selected pages. Rendering must
stay smooth on large PDFs (page cache architecture from M1 is reused).

### 4.5 Editing tools (Phase 4)

Floating toolbar: pen/eraser/highlighter/lasso/shape/text/image/undo/redo/zoom. Lasso:
select, move, resize, rotate, recolor, copy/paste, duplicate, delete. Shape recognition
(line, arrow, circle, rectangle, triangle) with hold-to-convert.

### 4.6 UI (Phase 5 polish; minimal M1 shell)

Three areas: notebook sidebar, central canvas, floating toolbar. Smooth zoom/pan, two-finger
gestures where supported, keyboard shortcuts, light/dark themes, distraction-free full screen,
configurable UI scaling.

### 4.7 Productivity (Phases 5–6)

Text boxes, image insertion, bookmarks, tags, handwriting OCR and search (Windows Ink
analyzer where feasible), voice recording (optional module), import/export PNG/JPEG/PDF/SVG,
local backup and crash recovery.

## 5. Storage requirements

- Local SQLite metadata + efficient stroke serialization (vectors preserved, never flattened).
- Incremental autosave, autosave recovery, crash protection, local backups.
- Native `.inkflow` format keeps editable vector strokes.
- No mandatory account, cloud, or subscription. Everything works offline.

## 6. Non-goals

- No cloud sync in v1. No collaboration. No mobile/companion apps.
- No manufacturer-driver SDK integration (uses Windows pointer APIs only).
- No flattened-only export as the primary format.

## 7. Success criteria for Milestone 1

1. A user opens InkFlow, moves a Huion/XP-Pen pen over the canvas, and ink appears beneath the
   pen with smooth, pressure-varying width.
2. Writing for several minutes continuously shows no progressive lag and no dropped-input
   artifacts (verified by user on real hardware; instrumentation records packet statistics).
3. Erase (both modes), undo, redo, color/thickness changes work.
4. Diagnostics panel shows detected devices, live pressure, and report rate.
5. `dotnet build` and the test suite pass.
