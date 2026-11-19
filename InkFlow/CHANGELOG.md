# InkFlow Changelog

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