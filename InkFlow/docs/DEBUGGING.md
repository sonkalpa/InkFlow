# Debugging

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
How to diagnose failures fast, where the signals live, and what we already learned the hard way.
Add a runbook entry after every non-trivial incident.
-->

## 1. Workflow

1. Reproduce with the smallest possible input.
2. Stabilise — does it fail every time, or only under a condition?
3. Isolate the layer: UI, API, DB, integration, environment.
4. Hypothesise and change one variable at a time.
5. Fix the cause, not the symptom.
6. Add a regression test.
7. Record it in this file.

## 2. Tools

| Need | Tool | Where |
|------|------|-------|
| Logs | | |
| Breakpoints | | |
| Network inspection | | |
| DB inspection | | |

## 3. Where to look

| Signal | Location | Retention |
|--------|----------|-----------|
| App logs | | |
| Error tracking | | |
| Metrics | | |
| Traces | | |
| DB logs | | |

## 4. Common signatures

| Symptom | Likely cause | Check | Fix |
|---------|--------------|-------|-----|
| | | | |

## 5. Runbooks

<!-- Copy per recurring failure. -->

### Symptom: …

- **Detect:**
- **Mitigate:**
- **Root cause:**
- **Prevent:**

## 6. Known issues

| ID | Symptom | Workaround | Status |
|----|---------|------------|--------|
| | | | |

## 7. Escalation

_Who to contact, and what evidence to include: request ID, timestamp, environment, minimal repro._

## 8. Postmortem template

- **Impact:**
- **Timeline (UTC):**
- **Root cause:**
- **What went well / badly:**
- **Actions:** _owner, due date_
