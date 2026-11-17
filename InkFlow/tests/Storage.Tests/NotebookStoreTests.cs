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
}
