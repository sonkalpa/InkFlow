# Changelog

All notable changes to InkFlow are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Added
- `run.bat` launchers at repo root and `InkFlow/` folder
- Professional repo scaffolding: MIT license, contributing guide, code of conduct,
  security policy, issue/PR templates, CI workflow, changelog

### Changed
- `run.bat` now always builds and launches the **Release** build. The copy in
  `InkFlow/` forwards to the root launcher, so both entry points open the same
  current version.

### Fixed
- Launchers no longer start the stale Debug binary that made the previous version
  appear when running from either folder
- Ink disappearing on pen-up (RTB bake → retained per-stroke `DrawingVisual`)
- Drafts not saving while writing (dirty flag + 300 ms debounced save + force-save on close)
- Overlapping/retraced strokes losing ink (even-odd → nonzero fill rule)
- Live ink flicker mid-stroke (`RenderOpen` clearing before sub-pixel skip)
- Short stroke tails (pen-up point now included; stabilizer catch-up on large jumps)
- Title-bar minimize/maximize/close buttons unresponsive under `WindowChrome`

## [0.1.0] - 2026-11-17

### Added
- Milestone 1 core handwriting prototype (pressure ink, smoothing, outline geometry,
  brushes, erasers, undo/redo, toolbar, tablet diagnostics, autosave drafts)
- 48 automated tests across Input, Rendering, Storage
