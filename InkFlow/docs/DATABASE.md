# Database

> **Project:** InkFlow · **Status:** Active · **Updated:** 2026-12-19

## Engine and location

| Item | Value |
|---|---|
| Engine | SQLite via `Microsoft.Data.Sqlite` |
| Hosting | Local file; no database server |
| Default library | `%LOCALAPPDATA%\InkFlow\notebooks.db` |
| Settings | JSON file beside the notebook database |
| Query layer | `InkFlow.Storage.NotebookStore` |
| Journal | WAL; foreign keys enabled; synchronous mode `FULL` |

The database path is resolved by `NotebookStore.DefaultLibraryPath()`. Users can open the
storage folder and create a backup from Settings.

## Tables

### `notebooks`

One row per notebook. IDs are text GUIDs. Fields include `title`, `folder`, `favorite`,
`sort_order`, `created_utc`, `modified_utc`, and nullable `deleted_utc` and
`last_opened_utc` fields. `deleted_utc` implements the trash/soft-delete state; permanent
removal is an explicit purge operation.

### `pages`

One row per page, linked to `notebooks(id)` with `ON DELETE CASCADE`. Stores page title,
order, template, width/height, RGBA background, stroke count, timestamps, and an optional
serialized page `blob`. Strokes remain editable vector data rather than being flattened into
an image.

### `folders`

One row per folder path, with `created_utc`. Keeping folder rows separately allows empty
folders to persist. Notebook rows also store their current folder path.

## Indexes and relationships

- `idx_pages_notebook` on `(notebook_id, sort_order)` supports ordered page lookup.
- `idx_notebooks_order` on `(sort_order)` supports ordered notebook listing.
- `pages.notebook_id` references `notebooks.id`; deleting a notebook cascades to its pages.

## Schema changes and durability

`NotebookStore.EnsureSchema` creates missing tables and indexes. Existing library changes
are additive: the current startup migration adds `deleted_utc` and `last_opened_utc` when
absent and reconstructs folder rows from notebook paths. Preserve existing user data when
changing this schema. Add migration coverage to `Storage.Tests` and update this document in
the same change.

WAL mode and `synchronous=FULL` are configured when opening the library. Do not copy a live
SQLite file manually while its WAL is active; use the app's backup action or close the app
before file-level maintenance.

## Data handling

- Notebook data stays on the device; there is no cloud database or remote sync.
- Keep test fixtures synthetic. Never commit a user's library or backup.
- Use parameterized SQL for values and retain foreign-key enforcement.
- Settings and notebook storage can be reset through the app; back up first.

Source of truth: [`src/InkFlow.Storage/NotebookStore.cs`](../src/InkFlow.Storage/NotebookStore.cs)
and the serializers under `src/InkFlow.Documents/Serialization/`.
