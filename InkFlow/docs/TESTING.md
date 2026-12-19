# Testing

> **Project:** InkFlow · **Status:** Active · **Updated:** 2026-12-19

## Strategy

Use xUnit tests for deterministic logic in the Core, Input, Rendering, and Storage layers.
Build and run the WPF application on Windows. Hardware behavior such as tablet pressure,
hover, palm rejection, and pen-to-ink feel needs a manual check with the relevant device;
automated tests do not prove those performance targets.

## Test projects

| Project | Focus |
|---|---|
| `tests/Input.Tests` | Stroke input and input/core behavior |
| `tests/Rendering.Tests` | Rendering and page drawing behavior |
| `tests/Storage.Tests` | SQLite persistence, serialization, and settings |

The test projects target `net9.0-windows`; use a Windows machine with the .NET 9 SDK.

## Commands

Run from the `InkFlow/` directory:

| Task | Command |
|---|---|
| Restore | `dotnet restore InkFlow.sln` |
| Build | `dotnet build InkFlow.sln` |
| All automated tests | `dotnet test InkFlow.sln` |
| One test project | `dotnet test tests/Storage.Tests/Storage.Tests.csproj` |
| Run the app for manual checks | `dotnet run --project src/InkFlow.App` |

## Manual checks

- [ ] Open the library and create, rename, and reopen a notebook.
- [ ] Write with a pressure tablet and with a mouse/fixed-width mode.
- [ ] Check pressure and report-rate readings in Tablet diagnostics.
- [ ] Verify undo, redo, both eraser modes, and page zoom behavior.
- [ ] Close and reopen the app; confirm saved pages and strokes remain.
- [ ] Switch light/dark/system themes and check keyboard focus/accessibility names.
- [ ] Try the current app on a modest Windows device before making performance claims.

## Release gate

Run the build and automated test suite on Windows for code changes. Complete applicable
manual checks for input, rendering, persistence, and UI changes. Record failures and hardware
details in the project issue tracker and [DEBUGGING.md](DEBUGGING.md). A green automated
suite does not establish pen latency, frame rate, startup time, or WCAG conformance; report
those only after measuring them.
