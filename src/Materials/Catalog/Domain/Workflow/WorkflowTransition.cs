using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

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

    /// <summary>
    /// Czy <paramref name="actor"/> może wykonać to przejście na wersji w stanie <paramref name="current"/>. Odmowy w kolejności:
    /// wersja jest w innym stanie niż wyjściowy (409), brak uprawnienia (403), brak wymaganego komentarza (422), za długi
    /// komentarz (422). Sukces niesie komentarz po normalizacji.
    /// </summary>
    public Result<WorkflowStep> Authorize(VersionState current, EditorialActor actor, string? comment)
    {
        if (current != From)
        {
            return EditorialWorkflow.InvalidTransition(current, To);
        }

        if (!actor.Has(Permission))
        {
            return Failure.Forbidden(
                $"Przeniesienie wersji ze stanu {EnumText.ToText(From)} do {EnumText.ToText(To)} wymaga uprawnienia {EditorialWorkflow.PermissionText(Permission)}.");
        }

        var text = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (RequiresComment && text is null)
        {
            return Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.Required, "Odrzucenie wymaga komentarza."));
        }

        if (text?.Length > EditorialWorkflow.MaxCommentLength)
        {
            return Failure.Validation(ValidationError.ForField(
                "comment", CatalogErrorCodes.TooLong, $"Komentarz może mieć najwyżej {EditorialWorkflow.MaxCommentLength} znaków."));
        }

        return new WorkflowStep(this, actor, text);
    }

    public ReviewCommentChange ReviewComment => (From, To) switch
    {
        (VersionState.InReview, VersionState.Draft) => ReviewCommentChange.Set,
        (VersionState.Draft, VersionState.InReview) => ReviewCommentChange.Clear,
        _ => ReviewCommentChange.Keep,
    };
}
