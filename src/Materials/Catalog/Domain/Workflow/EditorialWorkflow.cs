using Materials.Catalog.Domain.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Domain.Workflow;

/// <summary>
/// Tabela przejść obiegu — jedyne miejsce, które mówi, co wolno (D5). Taka sama dla wersji materiału i wersji kursu;
/// wszystko, czego tu nie ma, to <c>invalid_transition</c>. Stan <c>withdrawn</c> jest końcowy.
/// </summary>
public static class EditorialWorkflow
{
    public const int MaxCommentLength = 2000;

    public static IReadOnlyList<WorkflowTransition> All { get; } =
    [
        new(VersionState.Draft, VersionState.InReview, EditorialPermission.Write),
        new(VersionState.InReview, VersionState.Approved, EditorialPermission.Review),
        new(VersionState.InReview, VersionState.Draft, EditorialPermission.Review, RequiresComment: true),
        new(VersionState.Approved, VersionState.Published, EditorialPermission.Publish),
        new(VersionState.Approved, VersionState.Draft, EditorialPermission.Publish),
        new(VersionState.Published, VersionState.Withdrawn, EditorialPermission.Publish),
    ];

    /// <summary>Stany wersji otwartej (w pracy); w linii języka może być najwyżej jedna otwarta wersja.</summary>
    public static IReadOnlyList<VersionState> OpenStates { get; } = [VersionState.Draft, VersionState.InReview, VersionState.Approved];

    /// <summary>Jedyny stan, w którym wersję wolno edytować (zapis szkicu).</summary>
    public const VersionState EditableState = VersionState.Draft;

    /// <summary>
    /// Zdjęcie opublikowanej wersji (<c>published → withdrawn</c>): jawne przejście z tabeli, a także skutek zastąpienia przez
    /// nowszą publikację w linii i usunięcia rodzica.
    /// </summary>
    public static WorkflowTransition Withdrawal { get; } = All.Single(t => t is { From: VersionState.Published, To: VersionState.Withdrawn });

    public static WorkflowTransition? Find(VersionState from, VersionState to)
        => All.FirstOrDefault(t => t.From == from && t.To == to);

    /// <summary>
    /// Czy <paramref name="actor"/> może przenieść wersję ze stanu <paramref name="from"/> do <paramref name="to"/>, w kolejności:
    /// przejście istnieje (409), uprawnienie (403), komentarz wymagany (422), długość komentarza (422).
    /// </summary>
    public static Result<WorkflowStep> Plan(VersionState from, VersionState to, EditorialActor actor, string? comment)
    {
        var transition = Find(from, to);
        if (transition is null)
        {
            return InvalidTransition(from, to);
        }

        if (!actor.Has(transition.Permission))
        {
            return Failure.Forbidden($"Przeniesienie wersji ze stanu {EnumText.ToText(from)} do {EnumText.ToText(to)} wymaga uprawnienia {PermissionText(transition.Permission)}.");
        }

        var text = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (transition.RequiresComment && text is null)
        {
            return Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.Required, "Odrzucenie wymaga komentarza."));
        }

        if (text?.Length > MaxCommentLength)
        {
            return Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.TooLong, $"Komentarz może mieć najwyżej {MaxCommentLength} znaków."));
        }

        return new WorkflowStep(transition, actor, text);
    }

    /// <summary>Nazwa uprawnienia w komunikatach (małymi literami, jak w kontrakcie).</summary>
    public static string PermissionText(EditorialPermission permission) => permission switch
    {
        EditorialPermission.Write => "write",
        EditorialPermission.Review => "review",
        EditorialPermission.Publish => "publish",
        EditorialPermission.Delete => "delete",
        _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, null),
    };

    /// <summary>
    /// Czy <paramref name="actor"/> ma uprawnienie do operacji redakcyjnej spoza tabeli przejść: zapis szkicu wymaga
    /// <see cref="EditorialPermission.Write"/>, usunięcie materiału albo kursu — <see cref="EditorialPermission.Delete"/>.
    /// Brak to ta sama porażka 403 co przy przejściu.
    /// </summary>
    public static Result<Done> Authorize(EditorialActor actor, EditorialPermission permission, string operation)
        => actor.Has(permission)
            ? Done.Value
            : Failure.Forbidden($"{operation} wymaga uprawnienia {PermissionText(permission)}.");

    /// <summary>Zapis szkicu (materiału albo kursu): uprawnienie <see cref="EditorialPermission.Write"/>.</summary>
    public static Result<Done> AuthorizeSave(EditorialActor actor) => Authorize(actor, EditorialPermission.Write, "Zapis szkicu");

    /// <summary>Usunięcie materiału albo kursu: uprawnienie <see cref="EditorialPermission.Delete"/>.</summary>
    public static Result<Done> AuthorizeDeletion(EditorialActor actor) => Authorize(actor, EditorialPermission.Delete, "Usunięcie");

    public static Failure InvalidTransition(VersionState from, VersionState to)
        => Failure.Conflict(CatalogErrorCodes.InvalidTransition,
            $"Przejście ze stanu {EnumText.ToText(from)} do {EnumText.ToText(to)} nie jest dozwolone.");

    /// <summary>Przegrana współbieżności przy zmianie wersji (zajęcie wiersza, zakleszczenie, indeks unikalny).</summary>
    public static Failure ConcurrencyConflict()
        => Failure.Conflict(CatalogErrorCodes.ConcurrencyConflict, "Wersję zmienił w międzyczasie ktoś inny. Odśwież ją i spróbuj ponownie.");
}
