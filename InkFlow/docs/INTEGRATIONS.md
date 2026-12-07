# Integrations

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
Every third-party system this project talks to, in either direction.
One detail section per integration, kept in sync with the code that calls it.
-->

## 1. Inventory

| ID | Service | Purpose | Direction | Protocol | Auth | Env vars | Owner |
|----|---------|---------|-----------|----------|------|----------|-------|
| I-001 | | | out | REST | | | |

**Direction:** outbound (we call them) · inbound (they call us) · both.

## 2. Integration detail

<!-- Copy this block per integration. -->

### I-000 — Service name

- **Purpose:**
- **Contract:** _endpoints/events used, link to their docs_
- **Auth & scopes:**
- **Payloads:** _request/response or event shape_
- **Retries & idempotency:**
- **Rate limits & quotas:**
- **Failure modes:** _timeout, 4xx, 5xx, duplicate delivery_
- **Sandbox:** _how to test without production keys_
- **Monitoring:** _where failures surface_
- **Cost:**
- **Offboarding:** _how to revoke access and remove data_

## 3. Inbound webhooks

| Source | Event | Verification | Handler | Retry behavior |
|--------|-------|--------------|---------|----------------|
| | | | | |

## 4. Data mapping

| Our field | Their field | Transform | Notes |
|-----------|-------------|-----------|-------|
| | | | |

## 5. Testing

_How each integration is tested in CI and manually. Link [TESTING.md](TESTING.md)._

## 6. Secrets

_Reference env var names only. State storage and rotation owner._
