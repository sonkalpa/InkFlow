# InkFlow — Design

**Reference:** Apple (apple.com) design language, adapted to Windows (WPF).
Source of truth for tokens: `src/InkFlow.App/App.xaml` (light values) and
`src/InkFlow.App/ThemeManager.cs` (light and dark palettes). Keep both in sync.

## 1. Principles

- The canvas is the hero. Chrome stays neutral and recedes.
- One accent colour, used only for interactive and active states.
- Generous radii on controls (pill buttons, 18px cards), soft shadows.
- Light and dark themes are first-class; both are switched live by `ThemeManager`.

## 2. Colour tokens

| Token | Light | Dark | Use |
|---|---|---|---|
| `BgBrush` | `#F5F5F7` | `#000000` | Window and library background |
| `SurfaceBrush` | `#FFFFFF` | `#1C1C1E` | Cards, toolbars, inputs |
| `SurfaceAltBrush` | `#F5F5F7` | `#2C2C2E` | Canvas surround, hover fill |
| `SidebarBrush` | `#FBFBFD` | `#111113` | Library sidebar |
| `BorderBrush` | `#D2D2D7` | `#38383A` | Hairlines, dividers |
| `TextBrush` | `#1D1D1F` | `#F5F5F7` | Primary text |
| `TextMutedBrush` | `#6E6E73` | `#98989D` | Secondary text, hints |
| `AccentBrush` | `#0066CC` | `#2997FF` | Active tool, links, focus |
| `AccentHoverBrush` | `#0071E3` | `#4DA8FF` | Primary button hover |
| `AccentSoftBrush` | `#E5F0FB` | `#0D2A47` | Active/selected background |
| `DangerBrush` | `#FF3B30` | `#FF453A` | Destructive actions |
| `DangerSoftBrush` | `#FDECEB` | `#3A1B1A` | Destructive hover background |

Notebook cover gradients are user content and are intentionally excluded from the token set.

## 3. Shape and elevation

| Element | Radius | Notes |
|---|---|---|
| Buttons (tool, nav, segment, primary) | 980 (pill) | |
| Inputs, combo boxes, text boxes, menus | 12 | Text and selection controls |
| Notebook cards | 18 | |
| Notebook cover | 14 | |
| Section cards (Settings) | 18, padding 24/22, 16px stack gap | |

Shadows: `CardShadow` (blur 20, depth 2, opacity 0.06), `CardShadowHover` (blur 28, depth 6, opacity 0.12), `ToolbarShadow` (blur 24, depth 4, opacity 0.10), `ThumbShadow` (blur 6, depth 1, opacity 0.22), `SegmentShadow` (blur 8, depth 1, opacity 0.10), `ButtonShadow` (blur 10, depth 2, opacity 0.18). Page sheet shadow is unchanged.

## 4. Typography

- Family: `Segoe UI Variable Text, Segoe UI` (Apple SF Pro is not available on Windows).
- Page titles: 30px SemiBold. Section titles: 15px SemiBold. Body: 12.5–13px. Captions: 10.5–11.5px.

## 5. Components

Styles live in `App.xaml`: `ToolButton`, `ActiveToolButton`, `DangerToolButton`, `IconButton`, `PrimaryButton`, `SecondaryButton`, `DangerButton`, `NavItem`, `NavItemActive`, `PanelBorder`, `SectionCard`, `SettingsIconTile`, `ChipButton`, `SegmentTrack`, `SegmentButton`, `SegmentButtonActive`, `ToggleSwitch`, `CountBadge`, `KeyCap`, `SearchPill`, `ZoomGroup`, `CardActionButton`. Controls restyled globally: `TextBox`, `ComboBox`, `Slider`, `CheckBox`, `ProgressBar`, `ScrollBar`, `ListBox`, `ContextMenu`, `MenuItem`, `ToolTip`.

- **Icons (`Themes/Icons.xaml`, `Controls/Icon.cs`):** 53 monochrome 24×24 vector geometries fetched from [Lucide](https://lucide.dev) (`unpkg.com/lucide-static`, ISC licence). Zero icon fonts or Unicode glyphs. `Icon.cs` applies optical stroke clamping (`1.15–2.0px` screen-space) so tiny (11px) badges stay crisp and large (46px) empty-state icons stay delicate.
- **Toggle switches:** Settings and Tablet Diagnostics boolean options use `ToggleSwitch` (styled semantic `CheckBox`, 42×24 pill track, animated 18×18 sliding thumb with `CubicEase`, live theme-aware track brush).
- **Buttons & focus:** `DangerButton` and `DangerToolButton` use `DangerSoftBrush` on hover/pressed. Interactive controls use rounded accent keyboard focus visuals (`RoundedFocusVisual` / `PillFocusVisual`) instead of dotted Windows rectangles.
- **Sliders & scrollbars:** Both workspace `InkFlowSizeSlider` and global `Slider` use theme-aware `SurfaceBrush` thumbs (light and dark safe) with hover halos and subtle shadows. Scrollbars use thin rounded translucent pill thumbs without legacy arrow buttons.
- **Segmented control & badges:** Theme selection sits inside a `SegmentTrack` pill container (`BgBrush` track, equal 106px segments) with elevated active segment (`SegmentButtonActive`). Sidebar counts use `CountBadge`, search uses `SearchPill`, zoom stepper uses `ZoomGroup`, and keyboard shortcuts in Settings use `KeyCap` badges.
- **Settings page:** Centered 860px content column (shared by the header and scrolling cards, with a fixed scrollbar gutter). Every `SectionCard` opens with a 36px `SettingsIconTile` (soft accent background, Lucide icon) beside the title and description. Form rows use one shared two-column grid per card so all labels and controls line up; inputs, combo boxes and action buttons are 36px tall, and combos share a fixed 240px width. The About card uses a `SurfaceAltBrush` brand panel with the wordmark in `TextBrush`.
- **Destructive actions:** `DangerButton` uses a soft `DangerSoftBrush` fill and `DangerBrush` text, gaining a `DangerBrush` outline on hover/press.

## 6. Accessibility

- Text contrast target: `TextBrush` on `BgBrush` and `SurfaceBrush` should meet WCAG AA in both themes; verify the actual color pairs before claiming conformance.
- Focus: inputs and cards show the accent border on keyboard focus.
- Controls keep `AutomationProperties.Name` and tooltips.

## 7. Rules

- Do not hardcode colours in XAML or code-behind. Use `{DynamicResource ...}` tokens.
- Exception: user content (notebook cover gradients, ink colour palette).
- Styling changes must not change layout logic, bindings or behaviour.

## 8. External design resources

These resources are selected for the parts of the project they can help with. They are
references and optional authoring tools, not runtime dependencies. InkFlow remains a native
WPF app with zero paid dependencies.

| Resource | Appropriate use | InkFlow decision |
|---|---|---|
| [React Bits](https://reactbits.dev/) | Study interaction, motion, and visual composition ideas | Its components target React/CSS, so do not add their source or React/Tailwind packages to the WPF app. Recreate only suitable ideas with WPF styles and keep pen/canvas interactions restrained. |
| [v0](https://v0.app/docs) | Optional early UI exploration from a prompt or screenshot | Treat output as a disposable visual reference. Generated web code is not part of InkFlow's C# / WPF implementation. |
| [DESIGN.md format guide](https://designmd.ai/about) | Guidance for keeping design rules readable by coding tools | This file is InkFlow's design brief and the local WPF token files remain the implementation source of truth. |
| [Motionity](https://www.motionity.app/) | Optional creation of product walkthrough or promotional motion graphics | Use only for separately authored demo media if needed. It is not used to animate the app or process notebook content. |
| [Lucide Icons](https://lucide.dev/) | Free open-source monochrome vector icon set (ISC licence) | Adopted in `Themes/Icons.xaml` as 53 native WPF 24×24 `<Geometry>` path resources (fetched from `unpkg.com/lucide-static`). Zero runtime dependency. |
| [InkFlow on GitHub](https://github.com/sonkalpa/InkFlow) | Version history, issues, and source review | The project repository is already the source repository; external repositories should be evaluated individually before adopting code. |

Do not upload private source, notebook files, or user screenshots to external tools without
the project owner's direction. Before copying any third-party code or media into the repo,
check its license and keep any adopted dependency compatible with the zero-paid-dependency
constraint.

## 9. Status

- Light and dark palettes applied: done.
- Pill buttons, radii, heading weight, hardcoded colour cleanup: done.
- Upgraded Lucide vector icon library (53 icons), optical stroke scaling, animated `ToggleSwitch`, `SegmentTrack`, `SearchPill`, `KeyCap`, `CountBadge`, `DangerToolButton`, thin `ScrollBar`, rounded `ProgressBar`, dark-safe slider thumb, `DangerButton` hover fix, keyboard focus rings, and card-grouped Tablet Diagnostics: done.
- Settings page relayout (centered 860px column, icon tiles, aligned two-column form rows, 36px controls, placeholder for default folder, brand panel, readable wordmark): done. Verified light and dark on the running build (2026-12-29).

## Page zoom

Zoom controls live in the workspace toolbar after the page menu: zoom out, zoom level, zoom in, Fit (best fit), Width (fit width), and 100%. Shortcuts (workspace only, ignored while typing in a text box or combo box): Ctrl+0 best fit, Ctrl+1 actual size, Ctrl+Plus zoom in, Ctrl+Minus zoom out. Zoom is clamped to 25–400%. Stroke coordinates are never changed by zoom.

The page workspace scrolls both ways. The horizontal scrollbar appears only when the scaled page is wider than the viewport. Zoom changes keep the viewport centre in place where possible.

## Window chrome

InkFlow uses the standard Windows non-client frame. The OS draws and owns the title bar, the minimize/maximize/close buttons, Snap Layouts, window dragging, double-click maximize, resizing borders and the system menu. The app draws no caption buttons and sets no custom WindowChrome. Window state is exposed through the native frame; F11 maximises and restores.
