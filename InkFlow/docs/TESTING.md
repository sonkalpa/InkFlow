# Testing

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
What we test, at which level, with which tools, and what must pass before merge or release.
-->

## 1. Strategy

_What we test at which level, and what we deliberately do not test._

## 2. Levels

| Level | Scope | Tool | Runs in CI | Target |
|-------|-------|------|------------|--------|
| Unit | Pure logic | | Yes | |
| Integration | API + DB | | Yes | |
| E2E | Critical journeys | | Yes | |
| Manual | Exploratory, accessibility | — | No | Each release |

## 3. Commands

| Task | Command |
|------|---------|
| All tests | |
| Unit | |
| Integration | |
| E2E | |
| Coverage | |

## 4. Coverage

- Line/branch target:
- Critical paths that must always have tests:

## 5. Test data

_Factories, seeds, fixtures. Never use production data._

## 6. Critical journeys (E2E)

- [ ] Sign up → first core action
- [ ] Primary task end to end
- [ ] Error and empty states

## 7. Specialized testing

- **Accessibility:** keyboard pass, contrast, screen-reader spot check.
- **Performance:** budget, load test for …
- **Security:** authz matrix, input abuse, dependency audit.
- **Cross-browser / device:** …

## 8. CI gates

Merge requires: lint, typecheck, unit, integration, build. E2E runs on main and before release.

## 9. Flaky tests

Quarantine within 24 h, assign an owner, fix or delete within a week. Never merge on retry alone.

## 10. Manual QA checklist (per release)

- [ ] Happy paths
- [ ] Empty / error / loading states
- [ ] Mobile viewport
- [ ] Keyboard-only pass
- [ ] No console errors

## 11. Definition of done

- [ ] New behaviour covered by tests
- [ ] Tests pass locally and in CI
- [ ] Docs updated
