namespace InkFlow.Documents;

/// <summary>A notebook: an ordered set of pages. Ordering is by the list itself.</summary>
public sealed class Notebook
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "Untitled notebook";
    public List<Page> Pages { get; set; } = new();
    public string Folder { get; set; } = "";
    public bool Favorite { get; set; }
    public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ModifiedUtc { get; set; } = DateTimeOffset.UtcNow;
    /// <summary>Set while the notebook sits in Trash; null for live notebooks.</summary>
    public DateTimeOffset? DeletedUtc { get; set; }
    /// <summary>Last time the notebook was opened (Recent ordering), not when it was edited.</summary>
    public DateTimeOffset? LastOpenedUtc { get; set; }
}

/// <summary>
/// Library-list projection of a notebook — no pages loaded. Storage returns these
/// so the library UI can list hundreds of notebooks without decoding blobs.
/// </summary>
public readonly record struct NotebookSummary(
    Guid Id,
    string Title,
    string Folder,
    bool Favorite,
    int PageCount,
    DateTimeOffset CreatedUtc,
    DateTimeOffset ModifiedUtc,
    DateTimeOffset? DeletedUtc = null,
    DateTimeOffset? LastOpenedUtc = null);
