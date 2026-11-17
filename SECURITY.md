# Security Policy

## Supported versions

Only the latest commit on `main` is supported. There are no long-term support branches.

## Reporting a vulnerability

**Please do not open a public issue for security vulnerabilities.**

Report privately by emailing `sonkalpa123456@gmail.com` with:

- A description of the vulnerability
- Steps to reproduce
- Affected version / commit
- Any suggested mitigation

You will receive an acknowledgement within 7 days. Fixes are released as soon as
practical, and credit is given to reporters who request it.

## Scope

InkFlow is a local-only desktop application with no network access, no accounts,
and no telemetry. The primary security-relevant surfaces are file parsing
(`.inkdraft`, and future PDF import) and deserialization of stroke data.
