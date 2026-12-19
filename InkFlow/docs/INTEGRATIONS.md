# Integrations

> **Project:** InkFlow · **Status:** Active · **Updated:** 2026-12-19

## Runtime inventory

InkFlow has no remote service integrations, inbound webhooks, cloud sync, telemetry service,
or account provider. Network access is not required for normal note-taking.

| Boundary | Purpose | Data sent outside the device | Status |
|---|---|---:|---|
| Windows pointer/stylus APIs | Receive pen, touch, and mouse input | No | Used by the desktop app |
| SQLite through `Microsoft.Data.Sqlite` | Store notebook metadata and vector page data | No | Used locally |
| Optional browser-based design/media references | Visual research or separately authored demo media | Only if a person chooses to submit material | Not part of the app runtime; see [DESIGN.md](DESIGN.md) |

SQLite and Windows APIs are local platform/library boundaries, not hosted integrations. Their
implementation is described in [ARCHITECTURE.md](ARCHITECTURE.md) and [DATABASE.md](DATABASE.md).

## Inbound and outbound network activity

| Direction | Current behavior |
|---|---|
| Inbound | None; InkFlow does not host an API or webhook endpoint. |
| Outbound | None required by the app's note-taking features. |

Do not add telemetry, sync, authentication, or hosted services as an incidental dependency.
Any future network feature needs explicit product requirements, a data-flow review, and
updates to [PRD.md](PRD.md), [AUTHENTICATION.md](AUTHENTICATION.md), and this file.

## Development references

Websites and repositories used for design research are listed in [DESIGN.md](DESIGN.md).
They are not integrations and should not be represented as runtime dependencies here.
