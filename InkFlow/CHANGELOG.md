# InkFlow Changelog

## v0.2.2 — Writing page viewport

### Page layout

- **Root cause:** the ink surface *was* the workspace, so the "page" changed bounds with the
  window. Shrinking or snapping the window cropped any ink drawn on the wider surface, and
  there was no stable page edge to scale.
- The sheet now keeps its logical page bounds (`Page.Size`, Letter/A4) inside a `Viewbox`
  that scales it uniformly into the space the toolbar and status bar leave free. Scaling is
  render-time only, so stroke coordinates, hit-testing and pointer mapping are untouched.
- The Viewbox is top-aligned with a small gap (14 DIU): the page starts right under the
  toolbar, never floating in dead vertical space.
- Legacy pages written by the full-bleed surface keep every stroke:
  `PageGeometry.SizeThatFitsInk` grows the paper right/bottom to contain existing ink
  (+32 DIU) and the size is derived again from the strokes on every load. Ink is never
  moved, scaled or re-encoded, and no page metadata is rewritten just for layout.
- Captured pointers are clamped to the sheet edge, so strokes cannot land on invisible paper
  and later show up as page growth.
- PNG export still renders `InkSurface` at 2× its logical page size (the Viewbox ancestor is
  not included), verified with a real 3574×2112 export.

### Verified

- Maximised 2578×1458, split 1024×1100, narrow 700×900, short 1600×620, 1200×420 and
  500×800: page fully visible, aspect constant (1.694), ink-relative bounds constant within
  2 px across every resize.
- A stroke drawn at a known cursor path landed at the same page-relative point after
  resizing and after relaunch; undo/redo, stroke eraser, page navigation and templates
  still work.
- `dotnet build -c Release` — 0 warnings, 0 errors; `dotnet test` — 83/83 green.

## v0.2.1 — Responsive Layout & Windows Snap Layout Fix

### Layout Responsiveness

- **Removed `MinWidth="1100"` and `MinHeight="680"`** from `MainWindow` — window can now snap to true half-screen widths instead of being forced wider
- **Changed toolbar `StackPanel` to `WrapPanel`** — buttons wrap to multiple rows on narrow windows instead of overflowing
- **Made numerous `Width` → `MinWidth`** changes on ColorSwatch, TemplateCombo, SearchBox, and other elements — shrink-to-fit while preventing excessive shrinking
- **Removed fixed `Width="188" Height="214"`** from notebook cards — cards now size to content and wrap naturally via `WrapPanel`
- **Made sidebar collapsible** — added toggle button in title bar; `SidebarWidth` named element adjustable in code-behind; auto-hides in maximized mode
- **Enabled native Windows 11 Snap Layout** — changed `UseAeroCaptionButtons="False"` → `"True"` so the maximize button hit testing works natively

### Files Modified

- `src/InkFlow.App/MainWindow.xaml` — root layout, toolbar, sidebar, notebook grid, title bar
- `src/InkFlow.App/MainWindow.xaml.cs` — `UpdateSidebarState()`, `SidebarToggle_Click()`, `Window_StateChanged` integration

### Test Results

- `dotnet build InkFlow.sln -c Debug` — 0 warnings, 0 errors
- `dotnet test InkFlow.sln` — 76/76 green (28 Input, 16 Rendering, 32 Storage)

### Known Limitations

- Settings view column widths remain fixed (200px labels) — secondary view, can be made responsive in future iteration
- Notebook card natural size depends on content; very long titles may make cards taller
- Sidebar toggle visible only in non-maximized window state

### Build & Test Commands

```bash
dotnet build InkFlow.sln -c Debug
dotnet test InkFlow.sln
```