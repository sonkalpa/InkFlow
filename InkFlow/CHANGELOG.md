# InkFlow — Changelog

## Unreleased (Phase 2.5 — UI rebuild)

### Fixed
- **Icons rendered as empty rectangles.** An implicit `TextBlock` style set `FontFamily` and
  overrode the inherited font on auto-generated icon text runs, so icon-font glyphs fell back to
  tofu boxes. Icon fonts were abandoned entirely: icons are now embedded Lucide 24×24 geometry
  drawn by a custom `Icon` control — no font dependency, identical in both themes.
- **Theme changes did not repaint.** Palette brushes were frozen at BAML load; palette references
  in `App.xaml`, `MainWindow.xaml` and `DiagnosticsWindow.xaml` now use `{DynamicResource}`.
- **Pen thickness slider track-click did not persist.** `PenThicknessSlider_ValueChanged` updated
  the value and label but never wrote settings; a click on the slider track (no drag, no keyboard
  focus) silently reverted on restart. Now persists in the handler.
- Three pre-existing CS8622 nullability warnings in `StylusInputSource` touch handlers.

### Added
- Vector icon system (`Controls/Icon.cs`, `Themes/Icons.xaml`); tooltips on every icon-only button.
- `ThemeManager` with Light / Dark / System themes; System follows the Windows app theme live
  (registry polled every 10 s).
- Functional sidebar views: All Notes, Recent (real activity timestamps, live, persisted,
  30-day window), Favorites (star toggle, immediate, persisted), Folders (create/rename/delete/
  move with breadcrumbs), Trash (soft delete, restore, confirmed permanent delete, Empty Trash).
- Settings page in the existing design language: Appearance, Pen and paper (tool, colour,
  thickness, highlighter, page template/size), Notebooks (default folder, restore last),
  Storage and data (library path, size stats, back up, empty trash), About.
- `AppSettings` persisted as atomic JSON at `%LOCALAPPDATA%\InkFlow\settings.json`.
- Themed control templates (ComboBox, Slider, CheckBox, ListBox, ContextMenu, MenuItem),
  themed dialogs (`Dialogs.cs`), and app-wide crash logging (`crash.log`).

### Verified
- 76/76 automated tests (28 Input, 16 Rendering, 32 Storage).
- Debug and Release builds: 0 warnings, 0 errors.
- Interactive pass with real input: sidebar navigation, search (match/no-match/clear),
  Recent live ordering, favorites add/remove + empty state, folders CRUD, trash restore/purge,
  theme switching, all Settings controls persist across restart, keyboard shortcuts
  (Ctrl+L, Ctrl+F, Esc, PgUp/PgDn), notebook creation and ink persistence across restarts.
