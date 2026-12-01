using Materials.Catalog.Domain.Common;

namespace Materials.Catalog.Domain.Workflow;

/// <summary>Jedno dozwolone przejście obiegu: skąd, dokąd, jakie uprawnienie jest wymagane i czy wymaga komentarza.</summary>
public sealed record WorkflowTransition(VersionState From, VersionState To, EditorialPermission Permission, bool RequiresComment = false)
{
    /// <summary>Publikacja ustawia <c>PublishedAt</c>.</summary>
    public bool StampsPublication => To == VersionState.Published;

    /// <summary>
    /// Publikacja jest ważna tylko dla tej samej zawartości wersji, z której policzono blokady i zdarzenie: zajęcie
    /// wiersza sprawdza też jego <c>rowVersion</c>.
    /// </summary>
    public bool RequiresUnchangedContent => To == VersionState.Published;

    public ReviewCommentChange ReviewComment => (From, To) switch
    {
        (VersionState.InReview, VersionState.Draft) => ReviewCommentChange.Set,
        (VersionState.Draft, VersionState.InReview) => ReviewCommentChange.Clear,
        _ => ReviewCommentChange.Keep,
    };
}
