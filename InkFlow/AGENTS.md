# AGENTS.md — working agreement for AI agents

> **Project:** InkFlow · **Updated:** 2026-12-07

## Read first

1. `README.md`
2. `docs/PRD.md` and `docs/PLAN.md`
3. `docs/ARCHITECTURE.md`
4. `docs/SETUP.md`
5. `docs/GIT.md`
6. This file

## Project snapshot

InkFlow is a native Windows handwriting and note-taking app (C# / .NET 9, WPF, custom ink engine, zero paid dependencies). Current milestone: Milestone 1 (handwriting engine). Visual design follows the Apple-inspired token set in `docs/DESIGN.md`.

## Commands

| Task | Command |
|------|---------|
| Install | `dotnet restore InkFlow.sln` |
| Dev | `dotnet run --project src/InkFlow.App` |
| Test | `dotnet test InkFlow.sln` |
| Lint / format | Not configured |
| Build | `dotnet build InkFlow.sln` |

## Code map

| Path | Contains |
|------|----------|
| `src/InkFlow.App` | WPF shell, XAML, theme (`App.xaml`, `ThemeManager.cs`) |
| `src/InkFlow.Core` | Stroke model, smoothing, brushes, pressure curve |
| `src/InkFlow.Input` | Stylus/pointer input, diagnostics |
| `src/InkFlow.Rendering` | `InkSurface`, blend helpers |
| `src/InkFlow.Documents` | Notebook, page, page geometry, serialization |
| `src/InkFlow.Storage` | SQLite-backed notebook store, drafts, settings |
| `src/InkFlow.PDF` | Placeholder for Phase 3 |
| `tests/` | xUnit suites per layer |

## Conventions

- **Language / style:** C# 13, nullable enabled, file-scoped namespaces.
- **Naming:** PascalCase types and members; `_camelCase` private fields.
- **Error handling:** storage and input paths must not crash the app; log and continue.
- **Tests required for:** any change to core, input, rendering, documents or storage logic.
- **Commit style:** imperative, descriptive subject line (e.g. `Apply Apple-inspired design tokens`).

## Guardrails

- Never commit secrets, `.env` files, tokens or credentials.
- Never run destructive commands (`rm -rf`, `DROP`, force-push, prod migrations) without explicit approval.
- Do not edit generated files: `bin/`, `obj/`.
- Keep diffs small and scoped; no drive-by refactors.
- Styling changes must not alter behaviour, bindings or layout logic.
- Colours come from theme tokens (`{DynamicResource ...}`). Do not hardcode colours except user content (notebook cover gradients, ink palette).
- Update the relevant docs in the same change as the behaviour.
- Never edit inside the `GIT-LOG` markers in `docs/GIT.md`; the hook regenerates that block.
- Do not invent APIs, env vars or data — check the docs and the code first.

## Definition of done

- [ ] Acceptance criteria met
- [ ] Tests pass and cover new paths
- [ ] Docs updated (PRD / FEATURE / API / DATABASE / AUTHENTICATION as applicable)
- [ ] No secrets, no debug leftovers, no dead code
- [ ] Git log current in `docs/GIT.md` (automatic after commit)
- [ ] Documentation check passes: `init-project-docs.ps1 -Check`

## MCP connections

None configured. See [docs/MCP.md](docs/MCP.md).

## Skills

None project-specific.

## Subagents

None project-specific.

## Known traps

- The `InkFlow/` root also holds `PRD.md`, `ARCHITECTURE.md`, `ROADMAP.md`, `TASKS.md` and `CHANGELOG.md` from earlier work. The `docs/` set is the standard required by the global rules; keep facts in one place and link between them.
- Pen input is measured with `DiagnosticsCollector`; do not claim performance targets without measuring them.
