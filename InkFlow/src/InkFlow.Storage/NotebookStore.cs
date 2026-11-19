using InkFlow.Core;
using InkFlow.Documents;
using InkFlow.Documents.Serialization;
using Microsoft.Data.Sqlite;

namespace InkFlow.Storage;

/// <summary>
/// SQLite-backed notebook library (M2). Metadata and page blobs live in one database
/// file, so metadata updates and stroke blobs commit atomically and a backup is a
/// single file copy. Blob payloads are the compact v2 page format (see PageCodec) —
/// vectors are never flattened. WAL mode for crash safety while autosaving.
///
/// Trash is a soft delete (<c>deleted_utc</c>), so deleting from the library never
/// destroys ink; <see cref="PurgeNotebook"/> is the explicit permanent operation.
/// Folders are rows in their own table (so empty folders persist) plus the folder
/// path stored on each notebook.
/// </summary>
public sealed class NotebookStore : IDisposable
{
    private readonly SqliteConnection _db;
    private readonly string _dbPath;

    private NotebookStore(SqliteConnection db, string dbPath)
    {
        _db = db;
        _dbPath = dbPath;
        EnsureSchema();
    }

    /// <summary>Opens (creating if needed) the notebook library at <paramref name="dbPath"/>.</summary>
    public static NotebookStore Open(string dbPath)
    {
        string fullPath = Path.GetFullPath(dbPath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        var db = new SqliteConnection($"Data Source={fullPath}");
        db.Open();
        // WAL: readers never block the autosave writer; synchronous=FULL keeps a
        // power-loss window from corrupting the last committed transaction.
        Exec(db, "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA synchronous=FULL;");
        return new NotebookStore(db, fullPath);
    }

    /// <summary>Default library location in LocalApplicationData.</summary>
    public static string DefaultLibraryPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                     "InkFlow", "notebooks.db");

    public string DatabasePath => _dbPath;

    public void Dispose() => _db.Dispose();

    // ── Schema ───────────────────────────────────────────────────────────────

    private static void EnsureSchema(SqliteConnection db)
    {
        Exec(db, """
            CREATE TABLE IF NOT EXISTS notebooks (
                id              TEXT PRIMARY KEY,
                title           TEXT NOT NULL,
                folder          TEXT NOT NULL DEFAULT '',
                favorite        INTEGER NOT NULL DEFAULT 0,
                sort_order      INTEGER NOT NULL DEFAULT 0,
                created_utc     INTEGER NOT NULL,
                modified_utc    INTEGER NOT NULL
            );

            CREATE TABLE IF NOT EXISTS pages (
                id              TEXT PRIMARY KEY,
                notebook_id     TEXT NOT NULL REFERENCES notebooks(id) ON DELETE CASCADE,
                title           TEXT NOT NULL DEFAULT 'Page',
                sort_order      INTEGER NOT NULL DEFAULT 0,
                template        INTEGER NOT NULL DEFAULT 0,
                width           REAL NOT NULL,
                height          REAL NOT NULL,
                background_r    INTEGER NOT NULL,
                background_g    INTEGER NOT NULL,
                background_b    INTEGER NOT NULL,
                background_a    INTEGER NOT NULL,
                stroke_count    INTEGER NOT NULL DEFAULT 0,
                blob            BLOB,
                created_utc     INTEGER NOT NULL,
                modified_utc    INTEGER NOT NULL
            );

            CREATE INDEX IF NOT EXISTS idx_pages_notebook ON pages(notebook_id, sort_order);
            CREATE INDEX IF NOT EXISTS idx_notebooks_order ON notebooks(sort_order);

            CREATE TABLE IF NOT EXISTS folders (
                path            TEXT PRIMARY KEY,
                created_utc     INTEGER NOT NULL
            );
            """);

        // Additive migrations: existing Phase-2 libraries get Trash/Recent columns
        // without losing any data.
        EnsureColumn(db, "notebooks", "deleted_utc", "INTEGER");
        EnsureColumn(db, "notebooks", "last_opened_utc", "INTEGER");

        // Folders created before the folders table existed are re-derived once.
        Exec(db, $"""
            INSERT OR IGNORE INTO folders (path, created_utc)
            SELECT DISTINCT folder, {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}
            FROM notebooks WHERE folder <> '';
            """);
    }

    private void EnsureSchema() => EnsureSchema(_db);

    private static void EnsureColumn(SqliteConnection db, string table, string column, string type)
    {
        bool exists = false;
        using (var cmd = db.CreateCommand())
        {
            cmd.CommandText = $"PRAGMA table_info({table})";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                    break;
                }
            }
        }
        if (!exists) Exec(db, $"ALTER TABLE {table} ADD COLUMN {column} {type}");
    }

    private static void Exec(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    // ── Notebooks ────────────────────────────────────────────────────────────

    /// <summary>Creates a notebook with one blank first page using the supplied defaults.</summary>
    public Notebook CreateNotebook(string title, PageTemplate template = PageTemplate.Ruled,
                                   PageSize? size = null, string folder = "")
    {
        var now = DateTimeOffset.UtcNow;
        folder = NormalizeFolder(folder);
        var nb = new Notebook
        {
            Title = title,
            Folder = folder,
            CreatedUtc = now,
            ModifiedUtc = now,
        };
        var page = new Page
        {
            Title = "Page 1",
            Template = template,
            Size = size ?? PageSize.Letter,
            ModifiedUtc = now,
        };
        nb.Pages.Add(page);

        using var tx = _db.BeginTransaction();
        long order = NextOrder(_db, tx, "notebooks");

        Exec(_db, tx, "INSERT INTO notebooks (id, title, folder, favorite, sort_order, created_utc, modified_utc) " +
                      "VALUES ($id, $title, $folder, $fav, $ord, $created, $modified)",
            ("$id", nb.Id), ("$title", nb.Title), ("$folder", nb.Folder), ("$fav", nb.Favorite ? 1 : 0),
            ("$ord", order), ("$created", now.ToUnixTimeMilliseconds()), ("$modified", now.ToUnixTimeMilliseconds()));

        if (folder.Length > 0) EnsureFolderRows(_db, tx, folder);
        InsertPage(_db, tx, nb.Id, page, order: 0);
        tx.Commit();
        return nb;
    }

    /// <summary>Lightweight listing of live (non-trashed) notebooks — no blobs are decoded.</summary>
    public List<NotebookSummary> ListNotebooks() => QueryNotebooks("n.deleted_utc IS NULL", "n.sort_order");

    /// <summary>Lightweight listing of trashed notebooks, most recently deleted first.</summary>
    public List<NotebookSummary> ListTrash() => QueryNotebooks("n.deleted_utc IS NOT NULL", "n.deleted_utc DESC");

    private List<NotebookSummary> QueryNotebooks(string where, string order)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = $"""
            SELECT n.id, n.title, n.folder, n.favorite, n.created_utc, n.modified_utc,
                   n.deleted_utc, n.last_opened_utc,
                   (SELECT COUNT(*) FROM pages p WHERE p.notebook_id = n.id)
            FROM notebooks n WHERE {where} ORDER BY {order}
            """;
        using var r = cmd.ExecuteReader();
        var list = new List<NotebookSummary>();
        while (r.Read())
        {
            list.Add(new NotebookSummary(
                r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt64(3) != 0,
                (int)r.GetInt64(8),
                FromMs(r.GetInt64(4)), FromMs(r.GetInt64(5)),
                r.IsDBNull(6) ? null : FromMs(r.GetInt64(6)),
                r.IsDBNull(7) ? null : FromMs(r.GetInt64(7))));
        }
        return list;
    }

    private static DateTimeOffset FromMs(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms);

    /// <summary>Full load: notebook, pages in order, strokes decoded. Null if absent (including trashed).</summary>
    public Notebook? LoadNotebook(Guid id)
    {
        Notebook? nb = null;
        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = "SELECT id, title, folder, favorite, created_utc, modified_utc, deleted_utc, last_opened_utc " +
                              "FROM notebooks WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            nb = new Notebook
            {
                Id = r.GetGuid(0),
                Title = r.GetString(1),
                Folder = r.GetString(2),
                Favorite = r.GetInt64(3) != 0,
                CreatedUtc = FromMs(r.GetInt64(4)),
                ModifiedUtc = FromMs(r.GetInt64(5)),
                DeletedUtc = r.IsDBNull(6) ? null : FromMs(r.GetInt64(6)),
                LastOpenedUtc = r.IsDBNull(7) ? null : FromMs(r.GetInt64(7)),
            };
        }

        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = """
                SELECT id, title, sort_order, template, width, height,
                       background_r, background_g, background_b, background_a,
                       created_utc, modified_utc, blob
                FROM pages WHERE notebook_id = $id ORDER BY sort_order
                """;
            cmd.Parameters.AddWithValue("$id", id);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var page = new Page
                {
                    Id = r.GetGuid(0),
                    Title = r.GetString(1),
                    Template = (PageTemplate)r.GetInt64(3),
                    Size = new PageSize(r.GetDouble(4), r.GetDouble(5)),
                    Background = new RgbaColor((byte)r.GetInt64(6), (byte)r.GetInt64(7),
                                               (byte)r.GetInt64(8), (byte)r.GetInt64(9)),
                    CreatedUtc = FromMs(r.GetInt64(10)),
                    ModifiedUtc = FromMs(r.GetInt64(11)),
                };
                if (!r.IsDBNull(12))
                {
                    byte[] blob = (byte[])r.GetValue(12);
                    // Metadata row already carries template/size/title; decode the strokes
                    // from the blob but keep the authoritative row values.
                    try
                    {
                        var decoded = PageCodec.Decode(blob);
                        page.Strokes = decoded.Strokes;
                    }
                    catch (InvalidDataException)
                    {
                        // Corrupt blob: keep the page, drop its ink. Data loss beats a crash.
                        page.Strokes = new List<Stroke>();
                    }
                }
                nb.Pages.Add(page);
            }
        }
        return nb;
    }

    public void RenameNotebook(Guid id, string title) =>
        TouchNotebook(id, "SET title = $v", ("$v", title));

    public void SetNotebookFolder(Guid id, string folder) =>
        TouchNotebook(id, "SET folder = $v", ("$v", NormalizeFolder(folder)));

    public void SetNotebookFavorite(Guid id, bool favorite) =>
        TouchNotebook(id, "SET favorite = $v", ("$v", favorite ? 1 : 0));

    /// <summary>Generates a "copy" with independent pages, ids and stroke blobs.</summary>
    public Notebook? DuplicateNotebook(Guid id)
    {
        Notebook? src = LoadNotebook(id);
        if (src is null) return null;

        var now = DateTimeOffset.UtcNow;
        var copy = new Notebook
        {
            Title = src.Title.EndsWith("(copy)", StringComparison.OrdinalIgnoreCase)
                ? src.Title
                : $"{src.Title} (copy)",
            Folder = src.Folder,
            CreatedUtc = now,
            ModifiedUtc = now,
        };

        using var tx = _db.BeginTransaction();
        long order = NextOrder(_db, tx, "notebooks");
        Exec(_db, tx, "INSERT INTO notebooks (id, title, folder, favorite, sort_order, created_utc, modified_utc) " +
                      "VALUES ($id, $title, $folder, 0, $ord, $created, $modified)",
            ("$id", copy.Id), ("$title", copy.Title), ("$folder", copy.Folder), ("$ord", order),
            ("$created", now.ToUnixTimeMilliseconds()), ("$modified", now.ToUnixTimeMilliseconds()));
        if (copy.Folder.Length > 0) EnsureFolderRows(_db, tx, copy.Folder);

        for (int i = 0; i < src.Pages.Count; i++)
        {
            Page p = src.Pages[i];
            var clone = new Page
            {
                Title = p.Title,
                Template = p.Template,
                Size = p.Size,
                Background = p.Background,
                Strokes = new List<Stroke>(p.Strokes),
                CreatedUtc = now,
                ModifiedUtc = now,
            };
            InsertPage(_db, tx, copy.Id, clone, i);
            copy.Pages.Add(clone);
        }
        tx.Commit();
        return copy;
    }

    /// <summary>Moves a live notebook to Trash. Ink is untouched until purged.</summary>
    public bool TrashNotebook(Guid id)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "UPDATE notebooks SET deleted_utc = $now, modified_utc = $now " +
                          "WHERE id = $id AND deleted_utc IS NULL";
        cmd.Parameters.AddWithValue("$now", now);
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    public bool RestoreNotebook(Guid id)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "UPDATE notebooks SET deleted_utc = NULL, modified_utc = $now " +
                          "WHERE id = $id AND deleted_utc IS NOT NULL";
        cmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    /// <summary>Permanently deletes a trashed notebook and its pages.</summary>
    public bool PurgeNotebook(Guid id)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "DELETE FROM notebooks WHERE id = $id AND deleted_utc IS NOT NULL";
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    /// <summary>Permanently deletes every trashed notebook. Returns how many were removed.</summary>
    public int EmptyTrash()
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "DELETE FROM notebooks WHERE deleted_utc IS NOT NULL";
        return cmd.ExecuteNonQuery();
    }

    /// <summary>Records activity so Recent ordering survives restarts.</summary>
    public void MarkOpened(Guid id)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "UPDATE notebooks SET last_opened_utc = $now WHERE id = $id";
        cmd.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$id", id);
        cmd.ExecuteNonQuery();
    }

    /// <summary>Moves a notebook to a new position in the library ordering.</summary>
    public void MoveNotebook(Guid id, int position)
    {
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE notebooks SET sort_order = $v WHERE id = $id", ("$v", (long)position), ("$id", id));
        tx.Commit();
    }

    /// <summary>Permanently deletes a notebook and (by cascade) all of its pages.</summary>
    /// <remarks>Prefer <see cref="TrashNotebook"/> from the UI; this is the explicit purge path.</remarks>
    public bool DeleteNotebook(Guid id)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "DELETE FROM notebooks WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    // ── Folders ──────────────────────────────────────────────────────────────

    /// <summary>All folder paths, sorted. Includes empty folders created by the user.</summary>
    public List<string> ListFolders()
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT path FROM folders ORDER BY path";
        using var r = cmd.ExecuteReader();
        var list = new List<string>();
        while (r.Read()) list.Add(r.GetString(0));
        return list;
    }

    /// <summary>Creates a folder and any missing ancestors ("School/Math" creates "School").</summary>
    public void CreateFolder(string path)
    {
        string normalized = NormalizeFolder(path);
        if (normalized.Length == 0) return;
        using var tx = _db.BeginTransaction();
        EnsureFolderRows(_db, tx, normalized);
        tx.Commit();
    }

    /// <summary>Renames the last segment of a folder and every notebook below it.</summary>
    public bool RenameFolder(string oldPath, string newLeafName)
    {
        oldPath = NormalizeFolder(oldPath);
        string leaf = NormalizeFolder(newLeafName);
        if (oldPath.Length == 0 || leaf.Length == 0 || leaf.Contains('/')) return false;

        string parent = ParentFolder(oldPath);
        string newPath = parent.Length == 0 ? leaf : $"{parent}/{leaf}";
        if (newPath == oldPath) return true;

        using var tx = _db.BeginTransaction();

        var folderRewrites = new List<(string Old, string New)>();
        using (var cmd = _db.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT path FROM folders";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string p = r.GetString(0);
                if (IsSameOrChild(p, oldPath))
                    folderRewrites.Add((p, newPath + p[oldPath.Length..]));
            }
        }
        foreach (var (o, n) in folderRewrites)
        {
            Exec(_db, tx, "DELETE FROM folders WHERE path = $p", ("$p", o));
            Exec(_db, tx, "INSERT OR IGNORE INTO folders (path, created_utc) VALUES ($p, $c)",
                ("$p", n), ("$c", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
        }

        RewriteNotebookFolders(_db, tx, oldPath, newPath, parent);
        tx.Commit();
        return true;
    }

    /// <summary>
    /// Deletes a folder (and nested folder rows). Notebooks inside are moved to the
    /// parent folder — deleting a folder never deletes notes.
    /// </summary>
    public bool DeleteFolder(string path)
    {
        path = NormalizeFolder(path);
        if (path.Length == 0) return false;
        string parent = ParentFolder(path);

        using var tx = _db.BeginTransaction();
        var doomed = new List<string>();
        using (var cmd = _db.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT path FROM folders";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string p = r.GetString(0);
                if (IsSameOrChild(p, path)) doomed.Add(p);
            }
        }
        foreach (string p in doomed)
            Exec(_db, tx, "DELETE FROM folders WHERE path = $p", ("$p", p));

        if (parent.Length > 0) EnsureFolderRows(_db, tx, parent);
        RewriteNotebookFolders(_db, tx, path, parent, parent);
        tx.Commit();
        return true;
    }

    private static void RewriteNotebookFolders(SqliteConnection db, SqliteTransaction tx,
        string oldPrefix, string newPrefix, string fallback)
    {
        var moves = new List<(Guid Id, string Folder)>();
        using (var cmd = db.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT id, folder FROM notebooks";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string folder = r.GetString(1);
                if (!IsSameOrChild(folder, oldPrefix)) continue;
                string rewritten = newPrefix + folder[oldPrefix.Length..];
                rewritten = NormalizeFolder(rewritten);
                moves.Add((r.GetGuid(0), rewritten.Length == 0 ? fallback : rewritten));
            }
        }
        foreach (var (id, folder) in moves)
            Exec(db, tx, "UPDATE notebooks SET folder = $f WHERE id = $id", ("$f", folder), ("$id", id));
    }

    private static void EnsureFolderRows(SqliteConnection db, SqliteTransaction tx, string path)
    {
        string[] parts = NormalizeFolder(path).Split('/', StringSplitOptions.RemoveEmptyEntries);
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string current = "";
        foreach (string part in parts)
        {
            current = current.Length == 0 ? part : $"{current}/{part}";
            Exec(db, tx, "INSERT OR IGNORE INTO folders (path, created_utc) VALUES ($p, $c)",
                ("$p", current), ("$c", now));
        }
    }

    public static string NormalizeFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "";
        string[] parts = path.Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return string.Join('/', parts);
    }

    private static string ParentFolder(string path)
    {
        int i = path.LastIndexOf('/');
        return i < 0 ? "" : path[..i];
    }

    private static bool IsSameOrChild(string candidate, string root) =>
        candidate == root || candidate.StartsWith(root + "/", StringComparison.Ordinal);

    // ── Pages ────────────────────────────────────────────────────────────────

    /// <summary>Appends a page to a notebook.</summary>
    public void AddPage(Guid notebookId, Page page)
    {
        using var tx = _db.BeginTransaction();
        long order = NextOrder(_db, tx, "pages", notebookId);
        InsertPage(_db, tx, notebookId, page, order);
        TouchNotebook(_db, tx, notebookId);
        tx.Commit();
    }

    /// <summary>Duplicates a page (with its ink) directly after the original.</summary>
    public Page? DuplicatePage(Guid pageId)
    {
        Guid notebookId = default;
        string title = "Page";
        long order = 0;
        PageTemplate template = PageTemplate.Ruled;
        double width = PageSize.Letter.Width, height = PageSize.Letter.Height;
        byte br = 255, bg = 255, bb = 254, ba = 255;
        byte[]? blob = null;

        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = """
                SELECT notebook_id, title, sort_order, template, width, height,
                       background_r, background_g, background_b, background_a, blob
                FROM pages WHERE id = $id
                """;
            cmd.Parameters.AddWithValue("$id", pageId);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            notebookId = r.GetGuid(0);
            title = r.GetString(1);
            order = r.GetInt64(2);
            template = (PageTemplate)r.GetInt64(3);
            width = r.GetDouble(4);
            height = r.GetDouble(5);
            br = (byte)r.GetInt64(6);
            bg = (byte)r.GetInt64(7);
            bb = (byte)r.GetInt64(8);
            ba = (byte)r.GetInt64(9);
            blob = r.IsDBNull(10) ? null : (byte[])r.GetValue(10);
        }

        var now = DateTimeOffset.UtcNow;
        var copy = new Page
        {
            Title = title,
            Template = template,
            Size = new PageSize(width, height),
            Background = new RgbaColor(br, bg, bb, ba),
            CreatedUtc = now,
            ModifiedUtc = now,
        };
        if (blob is not null)
        {
            try { copy.Strokes = PageCodec.Decode(blob).Strokes; }
            catch (InvalidDataException) { copy.Strokes = new List<Stroke>(); }
        }

        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE pages SET sort_order = sort_order + 1 WHERE notebook_id = $n AND sort_order > $o",
            ("$n", notebookId), ("$o", order));
        InsertPage(_db, tx, notebookId, copy, order + 1);
        TouchNotebook(_db, tx, notebookId);
        tx.Commit();
        return copy;
    }

    /// <summary>Full save of a page: metadata + encoded strokes in one transaction.</summary>
    public void SavePage(Page page, Guid notebookId)
    {
        byte[] blob = PageCodec.Encode(page);
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, """
            UPDATE pages SET title = $title, template = $tpl, width = $w, height = $h,
                   background_r = $br, background_g = $bg, background_b = $bb, background_a = $ba,
                   stroke_count = $sc, blob = $blob, modified_utc = $mod
            WHERE id = $id
            """,
            ("$title", page.Title), ("$tpl", (long)page.Template), ("$w", page.Size.Width), ("$h", page.Size.Height),
            ("$br", page.Background.R), ("$bg", page.Background.G), ("$bb", page.Background.B), ("$ba", page.Background.A),
            ("$sc", (long)page.Strokes.Count), ("$blob", blob), ("$mod", page.ModifiedUtc.ToUnixTimeMilliseconds()),
            ("$id", page.Id));
        TouchNotebook(_db, tx, notebookId);
        tx.Commit();
    }

    /// <summary>
    /// Autosave hot path: replaces only the stroke blob and stroke count, leaving
    /// all other metadata untouched. One UPDATE, no full row rewrite.
    /// </summary>
    public void SavePageStrokes(Guid pageId, byte[] blob, int strokeCount)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE pages SET blob = $blob, stroke_count = $sc, modified_utc = $mod WHERE id = $id",
            ("$blob", blob), ("$sc", (long)strokeCount), ("$mod", now), ("$id", pageId));
        // Keep notebook activity honest for Recent/Favorites ordering.
        Exec(_db, tx, "UPDATE notebooks SET modified_utc = $mod " +
                      "WHERE id = (SELECT notebook_id FROM pages WHERE id = $id)",
            ("$mod", now), ("$id", pageId));
        tx.Commit();
    }

    /// <summary>Loads only the stroke blob for a page (page-open fast path).</summary>
    public byte[]? LoadPageBlob(Guid pageId)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "SELECT blob FROM pages WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", pageId);
        var result = cmd.ExecuteScalar();
        return result is byte[] b ? b : null;
    }

    public bool DeletePage(Guid pageId)
    {
        using var tx = _db.BeginTransaction();
        Guid notebookId = default;
        using (var cmd = _db.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT notebook_id FROM pages WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", pageId);
            var o = cmd.ExecuteScalar();
            if (o is null) return false;
            notebookId = Guid.Parse((string)o);
        }
        Exec(_db, tx, "DELETE FROM pages WHERE id = $id", ("$id", pageId));
        TouchNotebook(_db, tx, notebookId);
        tx.Commit();
        return true;
    }

    /// <summary>
    /// Moves a page to <paramref name="position"/> and renumbers the remaining pages so
    /// ordering stays deterministic (no duplicate sort_order values).
    /// </summary>
    public void MovePage(Guid pageId, int position)
    {
        using var tx = _db.BeginTransaction();
        Guid notebookId;
        using (var cmd = _db.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT notebook_id FROM pages WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", pageId);
            var o = cmd.ExecuteScalar();
            if (o is null) return;
            notebookId = Guid.Parse((string)o);
        }

        var ids = new List<Guid>();
        using (var cmd = _db.CreateCommand())
        {
            cmd.Transaction = tx;
            cmd.CommandText = "SELECT id FROM pages WHERE notebook_id = $n ORDER BY sort_order";
            cmd.Parameters.AddWithValue("$n", notebookId);
            using var r = cmd.ExecuteReader();
            while (r.Read()) ids.Add(r.GetGuid(0));
        }

        if (!ids.Remove(pageId)) return;
        ids.Insert(Math.Clamp(position, 0, ids.Count), pageId);
        for (int i = 0; i < ids.Count; i++)
            Exec(_db, tx, "UPDATE pages SET sort_order = $o WHERE id = $id", ("$o", (long)i), ("$id", ids[i]));
        TouchNotebook(_db, tx, notebookId);
        tx.Commit();
    }

    public void RenamePage(Guid pageId, string title)
    {
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE pages SET title = $v, modified_utc = $m WHERE id = $id",
            ("$v", title), ("$m", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), ("$id", pageId));
        tx.Commit();
    }

    // ── Maintenance ──────────────────────────────────────────────────────────

    /// <summary>Counts and on-disk size for the Settings storage panel.</summary>
    public LibraryStats GetStats()
    {
        int notebooks = 0, pages = 0, trashed = 0;
        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = """
                SELECT
                  (SELECT COUNT(*) FROM notebooks WHERE deleted_utc IS NULL),
                  (SELECT COUNT(*) FROM pages p JOIN notebooks n ON n.id = p.notebook_id WHERE n.deleted_utc IS NULL),
                  (SELECT COUNT(*) FROM notebooks WHERE deleted_utc IS NOT NULL)
                """;
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                notebooks = (int)r.GetInt64(0);
                pages = (int)r.GetInt64(1);
                trashed = (int)r.GetInt64(2);
            }
        }

        long bytes = 0;
        foreach (string suffix in new[] { "", "-wal", "-shm" })
        {
            string path = _dbPath + suffix;
            if (File.Exists(path)) bytes += new FileInfo(path).Length;
        }
        return new LibraryStats(notebooks, pages, trashed, bytes);
    }

    /// <summary>Consistent single-file backup (SQLite online backup API, includes WAL data).</summary>
    public void BackupTo(string destinationPath)
    {
        string full = Path.GetFullPath(destinationPath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        using var dest = new SqliteConnection($"Data Source={full}");
        dest.Open();
        _db.BackupDatabase(dest);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static long NextOrder(SqliteConnection db, SqliteTransaction tx, string table, Guid? notebookId = null)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = notebookId is null
            ? $"SELECT COALESCE(MAX(sort_order), -1) + 1 FROM {table}"
            : $"SELECT COALESCE(MAX(sort_order), -1) + 1 FROM {table} WHERE notebook_id = $nid";
        if (notebookId is not null) cmd.Parameters.AddWithValue("$nid", notebookId.Value);
        return (long)cmd.ExecuteScalar()!;
    }

    private static void InsertPage(SqliteConnection db, SqliteTransaction tx, Guid notebookId, Page page, long order)
    {
        byte[] blob = PageCodec.Encode(page);
        Exec(db, tx, """
            INSERT INTO pages (id, notebook_id, title, sort_order, template, width, height,
                               background_r, background_g, background_b, background_a,
                               stroke_count, blob, created_utc, modified_utc)
            VALUES ($id, $nid, $title, $ord, $tpl, $w, $h, $br, $bg, $bb, $ba, $sc, $blob, $created, $mod)
            """,
            ("$id", page.Id), ("$nid", notebookId), ("$title", page.Title), ("$ord", order),
            ("$tpl", (long)page.Template), ("$w", page.Size.Width), ("$h", page.Size.Height),
            ("$br", page.Background.R), ("$bg", page.Background.G), ("$bb", page.Background.B), ("$ba", page.Background.A),
            ("$sc", (long)page.Strokes.Count), ("$blob", blob),
            ("$created", page.CreatedUtc.ToUnixTimeMilliseconds()), ("$mod", page.ModifiedUtc.ToUnixTimeMilliseconds()));
    }

    private void TouchNotebook(Guid id, string setClause, params (string, object)[] extra)
    {
        using var tx = _db.BeginTransaction();
        TouchNotebook(_db, tx, id, setClause, extra);
        tx.Commit();
    }

    /// <summary>Updates a notebook column set + modified_utc inside an existing transaction.</summary>
    private static void TouchNotebook(SqliteConnection db, SqliteTransaction tx, Guid id,
        string? setClause = null, params (string, object)[] extra)
    {
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = setClause is null
            ? "UPDATE notebooks SET modified_utc = $m WHERE id = $id"
            : $"UPDATE notebooks {setClause}, modified_utc = $m WHERE id = $id";
        cmd.Parameters.AddWithValue("$m", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        cmd.Parameters.AddWithValue("$id", id);
        foreach (var (name, value) in extra)
            cmd.Parameters.AddWithValue(name, value);
        cmd.ExecuteNonQuery();
    }

    private static void Exec(SqliteConnection db, SqliteTransaction? tx, string sql, params (string, object)[] args)
    {
        using var cmd = db.CreateCommand();
        if (tx is not null) cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in args)
            cmd.Parameters.AddWithValue(name, value);
        cmd.ExecuteNonQuery();
    }
}

/// <summary>Library size/count projection for Settings → Application.</summary>
public readonly record struct LibraryStats(int Notebooks, int Pages, int TrashedNotebooks, long DatabaseBytes);
