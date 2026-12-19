# API

> **Project:** InkFlow · **Status:** Active · **Updated:** 2026-12-19

## Scope

InkFlow is a local Windows desktop application. It does not expose an HTTP API, webhooks,
public endpoints, or a remote client/server contract. The REST, bearer-token, pagination,
and CORS sections in the original scaffold did not apply and have been removed.

## Internal contracts

The app is split into C# projects. Public types and methods in those projects are the
internal contracts between layers; the source code and XML documentation are authoritative.
The current project map is in [ARCHITECTURE.md](ARCHITECTURE.md).

| Project | Contract boundary |
|---|---|
| `InkFlow.Core` | Stroke, brush, smoothing, and pressure behavior |
| `InkFlow.Input` | Device and pointer input delivered to the app |
| `InkFlow.Rendering` | Ink surface and page rendering operations |
| `InkFlow.Documents` | Notebook, page, and stroke document model |
| `InkFlow.Storage` | Local notebook/settings persistence |
| `InkFlow.App` | WPF views, commands, and user interaction |

When changing a public cross-project contract, update the XML comments, dependent call sites,
and the relevant feature, architecture, or storage documentation in the same change.

## Network and error behavior

There are no network requests to retry and no HTTP error codes to document. File and storage
failures are handled within the app and should leave user data recoverable; see
[DATABASE.md](DATABASE.md) and [DEBUGGING.md](DEBUGGING.md).

## Related documents

- Local persistence: [DATABASE.md](DATABASE.md)
- Runtime dependencies: [INTEGRATIONS.md](INTEGRATIONS.md)
- Authentication and security: [AUTHENTICATION.md](AUTHENTICATION.md)
- Automated and manual checks: [TESTING.md](TESTING.md)
