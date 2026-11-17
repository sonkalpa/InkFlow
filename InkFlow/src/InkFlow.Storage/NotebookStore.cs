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
/// </summary>
public sealed class NotebookStore : IDisposable
{
    private readonly SqliteConnection _db;

    private NotebookStore(SqliteConnection db)
    {
        _db = db;
        EnsureSchema();
    }

    /// <summary>Opens (creating if needed) the notebook library at <paramref name="dbPath"/>.</summary>
    public static NotebookStore Open(string dbPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(dbPath))!);
        var db = new SqliteConnection($"Data Source={dbPath}");
        db.Open();
        // WAL: readers never block the autosave writer; synchronous=FULL keeps a
        // power-loss window from corrupting the last committed transaction.
        Exec(db, "PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON; PRAGMA synchronous=FULL;");
        return new NotebookStore(db);
    }

    /// <summary>Default library location in LocalApplicationData.</summary>
    public static string DefaultLibraryPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                     "InkFlow", "notebooks.db");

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
            """);
    }

    private void EnsureSchema() => EnsureSchema(_db);

    private static void Exec(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    // ── Notebooks ────────────────────────────────────────────────────────────

    /// <summary>Creates a notebook with one blank first page.</summary>
    public Notebook CreateNotebook(string title)
    {
        var now = DateTimeOffset.UtcNow;
        var nb = new Notebook { Title = title, CreatedUtc = now, ModifiedUtc = now };
        var page = new Page { Title = "Page 1", ModifiedUtc = now };
        nb.Pages.Add(page);

        using var tx = _db.BeginTransaction();
        long order = NextOrder(_db, tx, "notebooks");

        Exec(_db, tx, "INSERT INTO notebooks (id, title, folder, favorite, sort_order, created_utc, modified_utc) " +
                      "VALUES ($id, $title, $folder, $fav, $ord, $created, $modified)",
            ("$id", nb.Id), ("$title", nb.Title), ("$folder", nb.Folder), ("$fav", nb.Favorite ? 1 : 0),
            ("$ord", order), ("$created", now.ToUnixTimeMilliseconds()), ("$modified", now.ToUnixTimeMilliseconds()));

        InsertPage(_db, tx, nb.Id, page, order: 0);
        tx.Commit();
        return nb;
    }

    /// <summary>Lightweight library listing — no blobs are decoded.</summary>
    public List<NotebookSummary> ListNotebooks()
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
            SELECT n.id, n.title, n.folder, n.favorite, n.created_utc, n.modified_utc,
                   (SELECT COUNT(*) FROM pages p WHERE p.notebook_id = n.id)
            FROM notebooks n ORDER BY n.sort_order
            """;
        using var r = cmd.ExecuteReader();
        var list = new List<NotebookSummary>();
        while (r.Read())
        {
            list.Add(new NotebookSummary(
                r.GetGuid(0), r.GetString(1), r.GetString(2), r.GetInt64(3) != 0,
                (int)r.GetInt64(6),
                DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(4)),
                DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(5))));
        }
        return list;
    }

    /// <summary>Full load: notebook, pages in order, strokes decoded. Null if absent.</summary>
    public Notebook? LoadNotebook(Guid id)
    {
        Notebook? nb = null;
        using (var cmd = _db.CreateCommand())
        {
            cmd.CommandText = "SELECT id, title, folder, favorite, created_utc, modified_utc FROM notebooks WHERE id = $id";
            cmd.Parameters.AddWithValue("$id", id);
            using var r = cmd.ExecuteReader();
            if (!r.Read()) return null;
            nb = new Notebook
            {
                Id = r.GetGuid(0),
                Title = r.GetString(1),
                Folder = r.GetString(2),
                Favorite = r.GetInt64(3) != 0,
                CreatedUtc = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(4)),
                ModifiedUtc = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(5)),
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
                    CreatedUtc = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(10)),
                    ModifiedUtc = DateTimeOffset.FromUnixTimeMilliseconds(r.GetInt64(11)),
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
        TouchNotebook(id, "SET folder = $v", ("$v", folder));

    public void SetNotebookFavorite(Guid id, bool favorite) =>
        TouchNotebook(id, "SET favorite = $v", ("$v", favorite ? 1 : 0));

    /// <summary>Moves a notebook to a new position in the library ordering.</summary>
    public void MoveNotebook(Guid id, int position)
    {
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE notebooks SET sort_order = $v WHERE id = $id", ("$v", (long)position), ("$id", id));
        tx.Commit();
    }

    /// <summary>Deletes a notebook and (by cascade) all of its pages.</summary>
    public bool DeleteNotebook(Guid id)
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = "DELETE FROM notebooks WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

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
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE pages SET blob = $blob, stroke_count = $sc, modified_utc = $mod WHERE id = $id",
            ("$blob", blob), ("$sc", (long)strokeCount),
            ("$mod", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), ("$id", pageId));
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

    /// <summary>Moves a page to a new position within its notebook.</summary>
    public void MovePage(Guid pageId, int position)
    {
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE pages SET sort_order = $v WHERE id = $id", ("$v", (long)position), ("$id", pageId));
        tx.Commit();
    }

    public void RenamePage(Guid pageId, string title)
    {
        using var tx = _db.BeginTransaction();
        Exec(_db, tx, "UPDATE pages SET title = $v, modified_utc = $m WHERE id = $id",
            ("$v", title), ("$m", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()), ("$id", pageId));
        tx.Commit();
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
