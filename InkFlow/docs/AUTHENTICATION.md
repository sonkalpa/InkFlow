# Authentication & Security

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
Who can do what, how identity is proven, and which controls protect the system.
Review this file whenever an auth flow, role or sensitive endpoint changes.
-->

## 1. Auth model

_Who authenticates (users, services, agents) and how. Describe the flow in 3–5 steps._

## 2. Identity providers

| Provider | Used for | Protocol | Notes |
|----------|----------|----------|-------|
| | | | |

## 3. Sessions & tokens

| Item | Value |
|------|-------|
| Access token | JWT, 15 min |
| Refresh token | Rotating, 30 days |
| Storage | `httpOnly; Secure; SameSite=Lax` cookie |
| Revocation | |
| MFA | |

## 4. Roles & permissions

| Role | Can | Cannot |
|------|-----|--------|
| Guest | | |
| User | | |
| Admin | | |

## 5. Protected surfaces

| Route / resource | Public? | Required role | Notes |
|------------------|---------|---------------|-------|
| | | | |

## 6. Security controls

- [ ] Input validated server-side against a schema.
- [ ] Output encoded; no raw HTML injection.
- [ ] CSRF protection on cookie-authenticated mutations.
- [ ] CORS allowlist; no `*` together with credentials.
- [ ] Rate limiting on auth and write endpoints.
- [ ] Passwords hashed with Argon2id (or bcrypt cost ≥ 12).
- [ ] Secrets in env/secret manager, never in git.
- [ ] Security headers: CSP, HSTS, `X-Content-Type-Options`, `Referrer-Policy`, frame protection.
- [ ] Dependency audit in CI.
- [ ] Logs redact tokens, passwords and PII.
- [ ] Uploads validated (type, size, isolated storage).
- [ ] Least-privilege database and service accounts.

## 7. Threat model

| Threat | Scenario | Mitigation | Residual risk |
|--------|----------|------------|---------------|
| Spoofing | | | |
| Tampering | | | |
| Repudiation | | | |
| Information disclosure | | | |
| Denial of service | | | |
| Elevation of privilege | | | |

## 8. Secrets

| Secret | Stored where | Rotated | Owner |
|--------|--------------|---------|-------|
| | | | |

## 9. Incident response

_Detect → contain → eradicate → recover → learn. Include contacts and channels._

## 10. Security tests

| Test | Type | Where it runs |
|------|------|---------------|
| | | |
