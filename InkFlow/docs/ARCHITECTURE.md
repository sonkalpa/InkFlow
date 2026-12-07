# Architecture

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
Explain how the system is built and why. Update the diagram when components change.
-->

## 1. Overview

_One paragraph: what the system does and how the pieces fit._

```mermaid
flowchart LR
  U[User] --> FE[Frontend]
  FE --> API[Backend API]
  API --> DB[(Database)]
  API --> EXT[Third-party services]
```

## 2. Stack

| Layer | Choice | Version | Why |
|-------|--------|---------|-----|
| Frontend | | | |
| Backend | | | |
| Database | | | |
| Hosting | | | |

## 3. Components

| Component | Responsibility | Owns data | Talks to |
|-----------|----------------|-----------|----------|
| | | | |

## 4. Data flow

_Number the path of a typical request. Mark trust boundaries (browser → server → DB)._

1. …
2. …

## 5. Environments

| Env | URL | Purpose | Data |
|-----|-----|---------|------|
| Local | | Development | Seeded |
| Staging | | Pre-release | Anonymised |
| Production | | Live | Real |

## 6. Authentication & authorization

_Summary only. Full model, roles and threat model live in [AUTHENTICATION.md](AUTHENTICATION.md)._

## 7. Security posture

_Trust boundaries, input validation, secrets handling, dependency policy. Details in AUTHENTICATION.md._

## 8. Performance & scaling

- Performance budget:
- Caching layers:
- Known bottlenecks:
- Scaling strategy:

## 9. Reliability

_Failure modes, timeouts, retries, graceful degradation, backups, recovery targets._

## 10. Observability

| Signal | Tool | Where |
|--------|------|-------|
| Logs | | |
| Metrics | | |
| Traces | | |
| Alerts | | |

## 11. Constraints

_Platform, budget, compliance, vendor lock-in, team size._

## Decision records

| ID | Date | Decision | Alternatives considered | Why |
|----|------|----------|-------------------------|-----|
| ADR-001 | | | | |
