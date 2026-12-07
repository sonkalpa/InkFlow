# MCP Connections

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
Every Model Context Protocol server this project relies on: what it is for, how it connects,
which tools are allowed, and what data may cross the boundary.
-->

## 1. Purpose

_What agent tooling this project relies on and why._

## 2. Servers

| Name | Transport | Endpoint / command | Auth | Scopes | Owner |
|------|-----------|--------------------|------|--------|-------|
| | stdio / http / sse | | | | |

## 3. Tools in use

| Server | Tool | Used for | Guardrails |
|--------|------|----------|------------|
| | | | |

## 4. Configuration

_Where config lives (`opencode.json`, user config), required env vars, and a safe example block. No secrets._

```jsonc
{
  "mcp": {
    "example": {
      "type": "local",
      "command": ["npx", "-y", "example-mcp"],
      "enabled": true
    }
  }
}
```

## 5. Data boundaries

_What may be sent to which server, and what must never leave the machine or the project._

- Allowed:
- Never:

## 6. Setup

1. Install / authenticate:
2. Add config:
3. Restart and verify:

## 7. Health check

_Command or prompt that proves the connection works._

## 8. Troubleshooting

| Symptom | Cause | Fix |
|---------|-------|-----|
| Server not listed | Config path or syntax | Validate JSON, restart |
| Auth error | Expired token / missing env | Re-auth, check env |

## 9. Adding a server

- [ ] Justify the need and the data exposure.
- [ ] Pin the version.
- [ ] Request least-privilege scopes.
- [ ] Store secrets in env, never in config committed to git.
- [ ] Document it here and in `AGENTS.md`.
- [ ] Run the health check and record the result.

## 10. Revocation

_How to disable a server and rotate its credentials._
