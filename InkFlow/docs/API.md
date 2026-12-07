# API

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
Contract documentation. The OpenAPI/schema file is the machine source of truth; this file explains intent.
-->

## 1. Conventions

| Item | Value |
|------|-------|
| Base URL | |
| Versioning | `/v1`, additive changes only |
| Auth | Bearer token — see [AUTHENTICATION.md](AUTHENTICATION.md) |
| Content type | `application/json` |
| Errors | RFC 9457 `application/problem+json` |
| Pagination | Cursor (`?cursor=&limit=`) |
| Idempotency | `Idempotency-Key` on POST |
| Rate limits | |
| CORS | Allowlist only |

## 2. Endpoints

| Method | Path | Purpose | Auth | Success | Errors |
|--------|------|---------|------|---------|--------|
| GET | `/v1/health` | Liveness | none | 200 | — |
| | | | | | |

## 3. Endpoint detail

<!-- Copy this block per endpoint. -->

### `POST /v1/example`

- **Purpose:**
- **Auth / scopes:**
- **Request:**

```json
{}
```

- **Response `201`:**

```json
{}
```

- **Errors:**
- **Notes:**

## 4. Error codes

| Code | HTTP | Meaning | Client action |
|------|------|---------|---------------|
| `invalid_request` | 400 | Validation failed | Fix payload |
| `unauthorized` | 401 | Missing/invalid token | Re-authenticate |
| `forbidden` | 403 | Role lacks permission | Do not retry |
| `not_found` | 404 | Resource missing | — |
| `rate_limited` | 429 | Quota exceeded | Back off |
| `internal` | 500 | Unexpected failure | Retry with backoff |

## 5. Webhooks

| Event | Direction | Payload | Retry policy | Signature |
|-------|-----------|---------|--------------|-----------|
| | | | | |

## 6. Integrations

_Third-party services are documented in [INTEGRATIONS.md](INTEGRATIONS.md)._

## 7. Contract source of truth

_OpenAPI file, generated client, or schema path. Regeneration command._
