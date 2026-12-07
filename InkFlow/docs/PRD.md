# Product Requirements Document (PRD)

> **Project:** InkFlow · **Status:** Living document · **Owner:** Sonkalpa Borah · **Updated:** 2026-12-07

Full product vision and feature detail: [../PRD.md](../PRD.md). This file keeps the requirement IDs and success criteria that tests and docs link to.

## 1. Problem & context

Owners of budget graphics tablets (Huion, XP-Pen, entry-level Wacom) get a poor writing experience on Windows: lag, jagged ink, and no pressure response. Premium note apps are tied to iPad. InkFlow is a native Windows notebook with a dedicated handwriting engine.

## 2. Goals

| ID | Goal | Measure of success |
|----|------|--------------------|
| G-1 | Ink appears under the pen with smooth, pressure-varying width | Verified on real hardware (Manual checklist, TESTING.md) |
| G-2 | Writing stays responsive over long sessions | No progressive lag over several minutes of writing (manual) |
| G-3 | Notes are local, offline and durable | Autosave and restart keep all ink (Storage tests + manual) |

## 3. Non-goals

- Cloud sync, accounts, collaboration, mobile apps (v1).
- Manufacturer driver SDK integration. Windows pointer APIs only.
- Flattened-only export as the primary format.

## 4. Users

| Persona | Who they are | Primary need |
|---------|--------------|--------------|
| Tablet note-taker | Student or professional with a budget pen tablet | Natural ink and a distraction-free canvas |
| Mouse/touch user | Writes with a mouse or touchscreen | Clean fixed-width ink still works |

## 5. Functional requirements

| ID | Requirement | Priority | Acceptance criteria |
|----|-------------|----------|---------------------|
| FR-001 | Pressure-sensitive variable-width strokes | Must | Width changes visibly between soft and firm press |
| FR-002 | Fixed-width mode for non-pressure devices and mice | Must | Toggle yields constant-width ink |
| FR-003 | Bézier smoothing with tunable stabilisation | Must | Unit tests cover smoothing; ink does not detach from pen |
| FR-004 | Stroke and pixel eraser | Must | Both modes remove ink; covered by tests |
| FR-005 | Undo / redo for stroke, erase and clear | Must | Undo/redo restores exact state after hundreds of strokes |
| FR-006 | Palm rejection while pen is in range | Must | Touch is ignored while pen in range (manual) |
| FR-007 | Diagnostics: devices, live pressure, report rate | Must | Diagnostics window shows all three |
| FR-008 | Notebooks, pages, templates, library, search | Must | Storage and UI verified (M2/M3 in TASKS.md) |
| FR-009 | Autosave with recovery and local backup | Must | 300 ms debounced save; WAL crash safety |
| FR-010 | Light / dark / system theme | Should | Theme switches live via `ThemeManager` |
| FR-011 | PDF import and annotation | Could | Phase 3, not started |

## 6. Non-functional requirements

| ID | Area | Target |
|----|------|--------|
| NFR-001 | Performance | ≥ 60 FPS while writing on modest hardware. **Unverified** until measured |
| NFR-002 | Accessibility | Text contrast meets WCAG AA in both themes (see DESIGN.md) |
| NFR-003 | Availability | Fully offline; no network dependency |
| NFR-004 | Privacy | No accounts; no data leaves the device; no PII in logs |
| NFR-005 | Startup | < 2 s to writable canvas. **Unverified** until measured |

## 7. Success metrics

| Metric | Baseline | Target | How measured |
|--------|----------|--------|--------------|
| Build and tests | 83 passing | All green | `dotnet test InkFlow.sln` |
| Pen-to-ink latency | Unknown — Sonkalpa Borah to confirm by 2026-12-14 | Visible lag: none | Manual on hardware |
| Report rate | Unknown — Sonkalpa Borah to confirm by 2026-12-14 | Stable Hz matching driver | Diagnostics window |

## 8. Scope & milestones

| Milestone | Scope | Exit criteria | Target date |
|-----------|-------|---------------|-------------|
| M1 Handwriting engine | Ink, eraser, undo, diagnostics | Manual tablet test passes | Unknown — Sonkalpa Borah to confirm by 2026-12-14 |
| M2 Notebook experience | Storage, library, templates, autosave | Complete (TASKS.md) | Done |
| M3 UI rebuild | Icons, sidebar, settings, theming | Complete (TASKS.md) | Done |
| M4 PDF | Import and annotation | Not started | Unknown — Sonkalpa Borah to confirm |

## 9. Assumptions, risks, open questions

| Type | Item | Owner | Status |
|------|------|-------|--------|
| Assumption | Users run Windows 10 1903+ or Windows 11, x64 | Sonkalpa Borah | Open |
| Risk | Performance targets not yet measured on hardware | Sonkalpa Borah | Open |
| Risk | Visual redesign not yet confirmed on a running build | Sonkalpa Borah | Open |
| Question | Final release date for M1 manual sign-off | Sonkalpa Borah | Open |

## Change log

| Date | Change | By |
|------|--------|----|
| 2026-12-07 | Filled from root PRD.md and TASKS.md; added requirement IDs | Agent |
