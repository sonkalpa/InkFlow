using InkFlow.Core;
using InkFlow.Documents;
using InkFlow.Documents.Serialization;
using InkFlow.Storage;

namespace Storage.Tests;

/// <summary>Runs each test against a fresh SQLite file in a temp directory.</summary>
public sealed class TempLibrary : IDisposable
{
    public string DbPath { get; }
    public NotebookStore Store { get; }

    public TempLibrary()
    {
        DbPath = Path.Combine(Path.GetTempPath(), "inkflow-tests", Guid.NewGuid().ToString("N"), "notebooks.db");
        Store = NotebookStore.Open(DbPath);
    }

    public void Dispose()
    {
        Store.Dispose();
        try { Directory.Delete(Path.GetDirectoryName(DbPath)!, recursive: true); } catch (IOException) { }
    }
}

public class NotebookStoreTests : IDisposable
{
    private readonly TempLibrary _lib = new();
    public void Dispose() => _lib.Dispose();

    [Fact]
    public void CreateNotebook_SetsDefaults_AndFirstPage()
    {
        Notebook nb = _lib.Store.CreateNotebook("Physics");

        Assert.NotEqual(Guid.Empty, nb.Id);
        Assert.Equal("Physics", nb.Title);
        Assert.Single(nb.Pages);
        Assert.Equal("Page 1", nb.Pages[0].Title);
        Assert.Empty(nb.Pages[0].Strokes);
        Assert.Equal(PageSize.Letter, nb.Pages[0].Size);
    }

    [Fact]
    public void ListNotebooks_ReturnsSummaries_InInsertionOrder_WithoutLoadingPages()
    {
        _lib.Store.CreateNotebook("A");
        _lib.Store.CreateNotebook("B");

        List<NotebookSummary> list = _lib.Store.ListNotebooks();

        Assert.Equal(2, list.Count);
        Assert.Equal("A", list[0].Title);
        Assert.Equal("B", list[1].Title);
        Assert.All(list, s => Assert.Equal(1, s.PageCount));
        Assert.All(list, s => Assert.False(s.Favorite));
    }

    [Fact]
    public void SaveLoadNotebook_RoundTripsPagesStrokesAndOrder()
    {
        Notebook nb = _lib.Store.CreateNotebook("Notes");
        var page2 = new Page { Title = "Page 2", Template = PageTemplate.Graph };
        var stroke = new Stroke { Id = 42, BaseWidth = 4 };
        stroke.Points.Add(new StrokePoint(1, 2, 0.5, 0));
        stroke.Points.Add(new StrokePoint(3, 4, 0.9, 1000));
        stroke.RecomputeBounds(1);
        page2.Strokes.Add(stroke);
        _lib.Store.AddPage(nb.Id, page2);

        Notebook? loaded = _lib.Store.LoadNotebook(nb.Id);

        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Pages.Count);
        Assert.Equal("Page 2", loaded.Pages[1].Title);
        Assert.Equal(PageTemplate.Graph, loaded.Pages[1].Template);
        Stroke s = loaded.Pages[1].Strokes.Single();
        Assert.Equal(42ul, s.Id);
        Assert.Equal(2, s.Points.Count);
        Assert.Equal(0.9, s.Points[1].Pressure, 2);
    }

    [Fact]
    public void SavePageStrokes_AutosavePath_UpdatesBlobOnly_AndIsVisibleOnLoad()
    {
        Notebook nb = _lib.Store.CreateNotebook("Notes");
        var stroke = new Stroke { Id = 1 };
        stroke.Points.Add(new StrokePoint(0, 0, 1, 0));
        stroke.RecomputeBounds(1);
        byte[] blob = PageCodec.Encode(
            new Page { Title = "Page 1", Strokes = { stroke } });

        _lib.Store.SavePageStrokes(nb.Pages[0].Id, blob, 1);

        Notebook? loaded = _lib.Store.LoadNotebook(nb.Id);
        Assert.NotNull(loaded);
        Assert.Single(loaded!.Pages[0].Strokes);
        Assert.Equal(1ul, loaded.Pages[0].Strokes[0].Id);

        var summary = _lib.Store.ListNotebooks().Single();
        Assert.Equal(1, summary.PageCount);
        Assert.Equal(nb.Id, summary.Id);
    }

    [Fact]
    public void MetadataOperations_Work()
    {
        Notebook nb = _lib.Store.CreateNotebook("Old");

        _lib.Store.RenameNotebook(nb.Id, "New");
        _lib.Store.SetNotebookFavorite(nb.Id, true);
        _lib.Store.SetNotebookFolder(nb.Id, "School");
        _lib.Store.MoveNotebook(nb.Id, 3);

        var s = _lib.Store.ListNotebooks().Single();
        Assert.Equal("New", s.Title);
        Assert.True(s.Favorite);
        Assert.Equal("School", s.Folder);

        Notebook? loaded = _lib.Store.LoadNotebook(nb.Id);
        Assert.True(loaded!.Favorite);
    }

    [Fact]
    public void DeleteNotebook_CascadesPages()
    {
        Notebook nb = _lib.Store.CreateNotebook("Doomed");
        _lib.Store.AddPage(nb.Id, new Page { Title = "extra" });

        Assert.True(_lib.Store.DeleteNotebook(nb.Id));
        Assert.False(_lib.Store.DeleteNotebook(nb.Id));   // already gone
        Assert.Empty(_lib.Store.ListNotebooks());

        byte[]? blob = _lib.Store.LoadPageBlob(nb.Pages[0].Id);
        Assert.Null(blob);                                 // cascade removed the page row
    }

    [Fact]
    public void PageOperations_RenameMoveDelete()
    {
        Notebook nb = _lib.Store.CreateNotebook("N");
        var p2 = new Page { Title = "second" };
        _lib.Store.AddPage(nb.Id, p2);

        _lib.Store.RenamePage(p2.Id, "renamed");
        _lib.Store.MovePage(p2.Id, 0);

        Notebook? loaded = _lib.Store.LoadNotebook(nb.Id);
        Assert.NotNull(loaded);
        Assert.Equal("renamed", loaded!.Pages.Single(p => p.Id == p2.Id).Title);

        Assert.True(_lib.Store.DeletePage(p2.Id));
        Assert.False(_lib.Store.DeletePage(p2.Id));
        loaded = _lib.Store.LoadNotebook(nb.Id);
        Assert.Single(loaded!.Pages);
    }

    [Fact]
    public void ReopeningStore_PersistsEverything()
    {
        Guid id;
        {
            using var store = NotebookStore.Open(_lib.DbPath);
            id = store.CreateNotebook("Durable").Id;
        }
        using var reopened = NotebookStore.Open(_lib.DbPath);

        var summary = Assert.Single(reopened.ListNotebooks());
        Assert.Equal("Durable", summary.Title);
        Assert.NotNull(reopened.LoadNotebook(id));
    }

    [Fact]
    public void CorruptBlob_LoadsPageWithNoInk_InsteadOfThrowing()
    {
        Notebook nb = _lib.Store.CreateNotebook("N");
        Guid pageId = nb.Pages[0].Id;
        _lib.Store.SavePageStrokes(pageId, new byte[] { 9, 9, 9, 9, 9 }, 0);

        Notebook? loaded = _lib.Store.LoadNotebook(nb.Id);

        Assert.NotNull(loaded);
        Assert.Empty(loaded!.Pages[0].Strokes);   // data loss, not a crash
    }

    // ── Phase 2 (final): trash, folders, duplicates, activity ────────────────

    [Fact]
    public void CreateNotebook_AppliesTemplateSizeAndFolder()
    {
        Notebook nb = _lib.Store.CreateNotebook("A4 grid", PageTemplate.Graph, PageSize.A4, "School/Math");

        Assert.Equal(PageTemplate.Graph, nb.Pages[0].Template);
        Assert.Equal(PageSize.A4, nb.Pages[0].Size);
        Assert.Equal("School/Math", nb.Folder);

        Notebook? loaded = _lib.Store.LoadNotebook(nb.Id);
        Assert.Equal(PageTemplate.Graph, loaded!.Pages[0].Template);
        Assert.Equal(PageSize.A4, loaded.Pages[0].Size);
        Assert.Contains("School", _lib.Store.ListFolders());
        Assert.Contains("School/Math", _lib.Store.ListFolders());
    }

    [Fact]
    public void Trash_IsSoftDelete_RestoreAndPurgeBehave()
    {
        Notebook nb = _lib.Store.CreateNotebook("Doomed");
        Guid pageId = nb.Pages[0].Id;

        Assert.True(_lib.Store.TrashNotebook(nb.Id));
        Assert.Empty(_lib.Store.ListNotebooks());
        NotebookSummary trashed = Assert.Single(_lib.Store.ListTrash());
        Assert.Equal(nb.Id, trashed.Id);
        Assert.NotNull(trashed.DeletedUtc);

        // Ink survives a trip to Trash.
        Assert.NotNull(_lib.Store.LoadPageBlob(pageId));

        Assert.True(_lib.Store.RestoreNotebook(nb.Id));
        Assert.Single(_lib.Store.ListNotebooks());
        Assert.Empty(_lib.Store.ListTrash());

        _lib.Store.TrashNotebook(nb.Id);
        Assert.True(_lib.Store.PurgeNotebook(nb.Id));
        Assert.Empty(_lib.Store.ListTrash());
        Assert.Null(_lib.Store.LoadNotebook(nb.Id));
        Assert.Null(_lib.Store.LoadPageBlob(pageId));   // cascade purge
    }

    [Fact]
    public void EmptyTrash_RemovesOnlyTrashedNotebooks()
    {
        Notebook keep = _lib.Store.CreateNotebook("keep");
        Notebook drop = _lib.Store.CreateNotebook("drop");
        _lib.Store.TrashNotebook(drop.Id);

        Assert.Equal(1, _lib.Store.EmptyTrash());

        Assert.Equal(keep.Id, Assert.Single(_lib.Store.ListNotebooks()).Id);
        Assert.Empty(_lib.Store.ListTrash());
    }

    [Fact]
    public void Folders_Persist_SupportNesting_RenameAndSafeDelete()
    {
        _lib.Store.CreateFolder("School");
        _lib.Store.CreateFolder("School/Math");
        Notebook nb = _lib.Store.CreateNotebook("Algebra", folder: "School/Math");

        var folders = _lib.Store.ListFolders();
        Assert.Contains("School", folders);
        Assert.Contains("School/Math", folders);

        Assert.True(_lib.Store.RenameFolder("School/Math", "Mathematics"));
        Assert.Equal("School/Mathematics", _lib.Store.LoadNotebook(nb.Id)!.Folder);
        Assert.Contains("School/Mathematics", _lib.Store.ListFolders());
        Assert.DoesNotContain("School/Math", _lib.Store.ListFolders());

        // Deleting a folder moves notes up — it never deletes ink.
        Assert.True(_lib.Store.DeleteFolder("School/Mathematics"));
        Assert.Equal("School", _lib.Store.LoadNotebook(nb.Id)!.Folder);
        Assert.DoesNotContain("School/Mathematics", _lib.Store.ListFolders());
        Assert.NotNull(_lib.Store.LoadNotebook(nb.Id));
    }

    [Fact]
    public void DuplicateNotebook_CopiesMetadataPagesAndStrokes()
    {
        Notebook src = _lib.Store.CreateNotebook("Original", PageTemplate.DotGrid, PageSize.A4, "Ideas");
        var stroke = new Stroke { Id = 7, BaseWidth = 3 };
        stroke.Points.Add(new StrokePoint(1, 1, 0.5, 0));
        stroke.Points.Add(new StrokePoint(5, 5, 1.0, 100));
        stroke.RecomputeBounds(1);
        var page2 = new Page { Title = "Inked", Strokes = { stroke } };
        _lib.Store.AddPage(src.Id, page2);

        Notebook? copy = _lib.Store.DuplicateNotebook(src.Id);

        Assert.NotNull(copy);
        Assert.NotEqual(src.Id, copy!.Id);
        Assert.Equal("Original (copy)", copy.Title);
        Assert.Equal("Ideas", copy.Folder);
        Assert.Equal(2, copy.Pages.Count);
        Assert.NotEqual(src.Pages[0].Id, copy.Pages[0].Id);
        Assert.Equal(PageTemplate.DotGrid, copy.Pages[0].Template);
        Assert.Single(copy.Pages[1].Strokes);
        Assert.Equal(7ul, copy.Pages[1].Strokes[0].Id);

        Notebook? reloaded = _lib.Store.LoadNotebook(copy.Id);
        Assert.Equal(2, reloaded!.Pages.Count);
        Assert.Single(reloaded.Pages[1].Strokes);
    }

    [Fact]
    public void DuplicatePage_InsertsCopyAfterOriginal_WithInk()
    {
        Notebook nb = _lib.Store.CreateNotebook("Notes");
        var p2 = new Page { Title = "second" };
        var stroke = new Stroke { Id = 11 };
        stroke.Points.Add(new StrokePoint(2, 2, 1, 0));
        stroke.RecomputeBounds(1);
        p2.Strokes.Add(stroke);
        _lib.Store.AddPage(nb.Id, p2);

        Page? copy = _lib.Store.DuplicatePage(p2.Id);

        Assert.NotNull(copy);
        Assert.NotEqual(p2.Id, copy!.Id);
        Notebook loaded = _lib.Store.LoadNotebook(nb.Id)!;
        Assert.Equal(3, loaded.Pages.Count);
        Assert.Equal("second", loaded.Pages[1].Title);
        Assert.Equal(copy.Id, loaded.Pages[2].Id);
        Assert.Single(loaded.Pages[2].Strokes);
    }

    [Fact]
    public void MovePage_ReordersAndRenumbersWithoutDuplicates()
    {
        Notebook nb = _lib.Store.CreateNotebook("N");
        var p2 = new Page { Title = "second" };
        var p3 = new Page { Title = "third" };
        _lib.Store.AddPage(nb.Id, p2);
        _lib.Store.AddPage(nb.Id, p3);

        _lib.Store.MovePage(p3.Id, 0);

        Notebook loaded = _lib.Store.LoadNotebook(nb.Id)!;
        Assert.Equal(new[] { "third", "Page 1", "second" },
            loaded.Pages.Select(p => p.Title).ToArray());
    }

    [Fact]
    public void MarkOpened_UpdatesRecentTimestamp_AndPersists()
    {
        Notebook nb = _lib.Store.CreateNotebook("Recent");
        Assert.Null(_lib.Store.ListNotebooks().Single().LastOpenedUtc);

        _lib.Store.MarkOpened(nb.Id);

        Assert.NotNull(_lib.Store.ListNotebooks().Single().LastOpenedUtc);

        using var reopened = NotebookStore.Open(_lib.DbPath);
        Assert.NotNull(reopened.ListNotebooks().Single().LastOpenedUtc);
    }

    [Fact]
    public void SavePageStrokes_UpdatesNotebookModifiedTime()
    {
        Notebook nb = _lib.Store.CreateNotebook("N");
        DateTimeOffset before = _lib.Store.ListNotebooks().Single().ModifiedUtc;
        Thread.Sleep(20);

        _lib.Store.SavePageStrokes(nb.Pages[0].Id, PageCodec.Encode(new Page()), 0);

        Assert.True(_lib.Store.ListNotebooks().Single().ModifiedUtc > before);
    }

    [Fact]
    public void GetStats_CountsLiveTrashedAndDatabaseBytes()
    {
        _lib.Store.CreateNotebook("A");
        Notebook b = _lib.Store.CreateNotebook("B");
        _lib.Store.AddPage(b.Id, new Page());
        Notebook c = _lib.Store.CreateNotebook("C");
        _lib.Store.TrashNotebook(c.Id);

        LibraryStats stats = _lib.Store.GetStats();

        Assert.Equal(2, stats.Notebooks);
        Assert.Equal(3, stats.Pages);
        Assert.Equal(1, stats.TrashedNotebooks);
        Assert.True(stats.DatabaseBytes > 0);
    }

    [Fact]
    public void BackupTo_ProducesReadableLibrary()
    {
        Notebook nb = _lib.Store.CreateNotebook("Backed up");
        _lib.Store.AddPage(nb.Id, new Page { Title = "extra" });
        string backup = Path.Combine(Path.GetDirectoryName(_lib.DbPath)!, "backup.db");

        _lib.Store.BackupTo(backup);

        using var copy = NotebookStore.Open(backup);
        NotebookSummary summary = Assert.Single(copy.ListNotebooks());
        Assert.Equal("Backed up", summary.Title);
        Assert.Equal(2, summary.PageCount);
    }

    [Fact]
    public void SchemaMigration_IsIdempotent_OnReopen()
    {
        _lib.Store.CreateFolder("X");
        using var reopened = NotebookStore.Open(_lib.DbPath);

        Assert.Contains("X", reopened.ListFolders());
        Assert.Empty(reopened.ListNotebooks());
    }
}
