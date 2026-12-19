# Authentication & Security

> **Project:** InkFlow · **Status:** Active · **Updated:** 2026-12-19

## Authentication model

InkFlow is a single-user local desktop app. It has no InkFlow account, sign-in flow, service
identity, roles, access tokens, refresh tokens, or remote protected routes. Access to the
Windows user profile is governed by the local operating system account and its file
permissions. Do not add account or token assumptions to the product without a requirements
change; see [PRD.md](PRD.md).

## Protected data and boundaries

| Data | Location / boundary | Guidance |
|---|---|---|
| Notebook database and vector strokes | Local application data (`%LOCALAPPDATA%\InkFlow\notebooks.db`) | Keep on the user's device; use the app's backup flow before maintenance. |
| App settings | Local application data beside the database | Do not put credentials or secrets in settings. |
| Source and build configuration | GitHub repository / developer workstation | Never commit credentials, signing keys, or user notebook data. |
| External design tools | Optional browser-based services | Do not send private code, notebook files, or user screenshots without the owner's direction. |

## Security controls

- No network listener or remote service is included in the app.
- Keep dependencies limited to the project needs and review licenses before adoption.
- Keep local notebook data under the current Windows user's profile.
- Preserve parameterized database operations and foreign-key constraints when changing
  storage code.
- Do not log notebook contents, credentials, or other private user data.
- Keep backups under user control and do not transmit them automatically.
- Review import and export paths for path validation and overwrite behavior when those
  features are added.

## Threats to consider

| Threat | Scenario | Mitigation / status |
|---|---|---|
| Data loss | Process interruption while saving | SQLite WAL and full synchronous writes are configured; backup/restore remains user-controlled. |
| Local disclosure | Another local account reads notebook files | Rely on Windows profile permissions; no app-level encryption is currently documented. |
| Malformed input | Corrupt or unexpected local data is loaded | Handle parsing/storage failures without crashing; add regression coverage for each discovered case. |
| Supply-chain issue | A package or copied component adds risk | Review necessity, license, and updates before adding it; no web UI packages are needed for the WPF app. |

## Secrets, incidents, and security tests

The app has no runtime secrets or authentication incident process. If a vulnerability or data
loss issue is found, record reproduction steps and affected versions in the project issue
tracker and add a regression check where practical. Security-sensitive changes must update
this file and [TESTING.md](TESTING.md).
