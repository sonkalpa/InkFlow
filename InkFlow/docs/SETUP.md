# Setup

> **Project:** InkFlow · **Status:** Active · **Owner:** Sonkalpa Borah · **Updated:** 2026-12-07

## 1. Prerequisites

| Tool | Version | Check |
|------|---------|-------|
| .NET SDK | 9.0 | `dotnet --version` |
| Windows | 10 (1903+) or 11, x64 | `winver` |
| Git | any recent | `git --version` |
| GitHub CLI (optional) | any | `gh --version` |

## 2. First-time setup

```powershell
git clone https://github.com/sonkalpa/InkFlow.git
cd InkFlow
dotnet restore InkFlow.sln
dotnet build InkFlow.sln
```

No `.env` file is required. InkFlow is offline-first and stores data locally.

## 3. Environment variables

| Name | Required | Example | Purpose | Where to get it |
|------|----------|---------|---------|-----------------|
| `INKFLOW_DEBUG` | no | `1` | Enables extra ink-surface diagnostics (`InkSurface.cs`) | Set locally |

Never commit real values. No secrets are used.

## 4. Common commands

| Task | Command |
|------|---------|
| Install | `dotnet restore InkFlow.sln` |
| Dev (run app) | `dotnet run --project src/InkFlow.App` |
| Test | `dotnet test InkFlow.sln` |
| Lint / format | Not configured |
| Build | `dotnet build InkFlow.sln` |

## 5. Local services

None. Storage is a local SQLite file under the user's app data folder.

## 6. Verify the install

- [ ] `dotnet build InkFlow.sln` reports 0 errors
- [ ] `dotnet test InkFlow.sln` passes (83 tests across Input, Rendering and Storage suites)
- [ ] App launches and shows the library

## 7. Troubleshooting

| Symptom | Cause | Fix |
|---------|-------|-----|
| `dotnet` not found | SDK not installed | Install .NET 9 SDK |
| Build fails on WPF types | Non-Windows host | Build on Windows |
| Pen does not register | Driver or input mode | Check Diagnostics window for detected devices |

## 8. Reset / teardown

Local library data lives in the InkFlow data folder (Settings → Storage → Open folder). Back up with Settings → Storage → Back up library before deleting anything.

## 9. Onboarding checklist

- [ ] Setup completed and verified
- [ ] Read `AGENTS.md`, `docs/PRD.md` and `docs/DESIGN.md`

## 10. Testing & debugging

Quick start above. Full procedures: [TESTING.md](TESTING.md) and [DEBUGGING.md](DEBUGGING.md).
