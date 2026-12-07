# Plan

> **Project:** InkFlow · **Status:** Active · **Owner:** Sonkalpa Borah · **Updated:** 2026-12-07

Task-level history lives in [../TASKS.md](../TASKS.md). This file tracks the current cycle.

## 1. Current objective

Finish the Apple-inspired visual pass and verify it on a running build, with M1 manual tablet sign-off still pending.

## 2. Milestones

| ID | Milestone | Exit criteria | Target | Status |
|----|-----------|---------------|--------|--------|
| M-1 | Handwriting engine (M1) | Manual tablet checklist passes | Unknown — Sonkalpa Borah to confirm by 2026-12-14 | Doing |
| M-2 | Notebook experience (M2) | Storage, library, templates, autosave | Done | Done |
| M-3 | UI rebuild (M3) | Icons, sidebar, settings, theming | Done | Done |
| M-4 | Apple-inspired design pass | Tokens applied, docs updated, visual check | 2026-12-14 | Review |

## 3. Work breakdown

| ID | Task | Depends on | Owner | Estimate | Status |
|----|------|------------|-------|----------|--------|
| T-001 | Apply design tokens (light, dark) | — | Agent | Done | Done |
| T-002 | Pill controls, radii, heading weight, theme-safe colours | T-001 | Agent | Done | Done |
| T-003 | Scaffold and fill `docs/` set | — | Agent | Done | Done |
| T-004 | Install git doc hook | T-003 | Agent | Done | Done |
| T-005 | Visual check of running app (light and dark) | T-002 | Sonkalpa Borah | Unknown | Todo |
| T-006 | Measure pen-to-ink latency and report rate | — | Sonkalpa Borah | Unknown | Todo |
| T-007 | Publish measured performance numbers (TASKS 1.20) | T-006 | Agent | Unknown | Todo |

**Status:** Todo · Doing · Blocked · Review · Done · Dropped

## 4. Testing plan

Link [TESTING.md](TESTING.md). Automated suites run on every change. Hardware checks (T-005, T-006) need the project owner.

## 5. Risks & blockers

| Risk / blocker | Impact | Mitigation | Owner |
|----------------|--------|------------|-------|
| No measured performance numbers | Targets stay unverified | T-006 before any claim | Sonkalpa Borah |
| Visual result not yet seen by owner | Design may need another pass | T-005 screenshot review | Sonkalpa Borah |
| Small control radii partly unchanged | Minor visual inconsistency | Reviewed in T-005 | Agent |

## 6. Decisions

| Date | Decision | Why |
|------|----------|-----|
| 2026-12-07 | Use Apple (apple.com) design language for the visual pass | Canvas-first, minimal chrome fits the PRD |
| 2026-12-07 | Keep user content colours (notebook covers, ink palette) out of tokens | Those are user data, not chrome |
| 2026-12-07 | Styling changes must not alter logic or bindings | Avoid regressions in working features |

## 7. Log

| Date | Update |
|------|--------|
| 2026-12-07 | Project scaffolded |
| 2026-12-07 | Apple tokens and pill controls committed and pushed (d378aa3) |
| 2026-12-07 | Git doc hook installed; PRD and PLAN filled from root docs |
