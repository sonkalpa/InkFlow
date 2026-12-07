# Database

> **Project:** InkFlow · **Status:** Draft · **Owner:** _unassigned_ · **Updated:** 2026-12-07

<!--
Schema documentation. Every table gets a section: purpose, columns, indexes, relationships.
Update in the same change as the migration.
-->

## 1. Engine

| Item | Value |
|------|-------|
| Engine & version | |
| Hosting | |
| ORM / query layer | |
| Migration tool | |

## 2. ERD

```mermaid
erDiagram
  USERS ||--o{ POSTS : writes
```

## 3. Tables

### `example_table`

_Purpose: what one row represents._

| Column | Type | Null | Default | Constraints |
|--------|------|------|---------|-------------|
| `id` | uuid | no | `gen_random_uuid()` | PK |
| `created_at` | timestamptz | no | `now()` | |

**Indexes:** `idx_example_...`
**Relationships:** …
**Notes:** …

<!-- Copy the block above for every table. -->

## 4. Conventions

- snake_case, plural table names.
- Primary keys: UUID v7 (or bigint identity — pick one and stay consistent).
- All timestamps `timestamptz`, stored in UTC.
- Soft delete policy: _none / `deleted_at` on which tables_.
- Foreign keys always declared; cascade rules explicit.

## 5. Migrations

- Forward-only, reviewed, tested on a copy first.
- Never edit an applied migration.
- Destructive changes require a backup and a written rollback note.
- One logical change per migration; name it `YYYYMMDDHHMM_description`.

## 6. Access & security

- Roles and least privilege:
- Row-level security: _enabled on which tables_.
- PII columns and handling:
- Encryption at rest / in transit:
- Who can run migrations in production:

## 7. Seeds & fixtures

_How to load local data; where seed files live._

## 8. Backup & retention

| What | Frequency | Retention | Restore tested |
|------|-----------|-----------|----------------|
| | | | |

## 9. Known issues

| Issue | Impact | Workaround |
|-------|--------|------------|
| | | |
