using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.Workflow;

public static class EditorialVersionErrors
{
    public static readonly Failure WriteRequired = Failure.Forbidden("Operacja wymaga uprawnienia write.");

    public static readonly Failure ReviewRequired = Failure.Forbidden("Operacja wymaga uprawnienia review.");

    public static readonly Failure PublishRequired = Failure.Forbidden("Operacja wymaga uprawnienia publish.");

    public static readonly Failure DeleteRequired = Failure.Forbidden("Usunięcie wymaga uprawnienia delete.");

    public static readonly Failure CommentRequired =
        Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.Required, "Odrzucenie wymaga komentarza."));

    public static readonly Failure RemarkRequired =
        Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.Required, "Uwaga nie może być pusta."));

    public static Failure CommentTooLong(int maxLength)
        => Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.TooLong, $"Komentarz może mieć najwyżej {maxLength} znaków."));

    public static readonly Failure PublishAtRequired =
        Failure.Validation(ValidationError.ForField("publishAt", CatalogErrorCodes.Required, "Podaj dzień i godzinę publikacji."));

    public static readonly Failure PublishAtInPast =
        Failure.Validation(ValidationError.ForField("publishAt", CatalogErrorCodes.InvalidValue, "Termin publikacji musi być w przyszłości."));

    public static readonly Failure ExperienceRequired =
        Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");

    public static readonly Failure UnknownAction = Failure.Validation(
        ValidationError.ForField("action", CatalogErrorCodes.InvalidValue, "Akcja to submit, approve, reject, recall, send_back, publish, withdraw, comment, schedule albo unschedule."));

    public static Failure NotFound(Guid versionId) => Failure.NotFound($"Wersja {versionId} nie istnieje.");

    public static readonly Failure NotEditable = Failure.Conflict(CatalogErrorCodes.VersionNotEditable, "Edytować można tylko szkic.");

    public static readonly Failure NotDiscardable = Failure.Conflict(CatalogErrorCodes.VersionNotEditable, "Porzucić można tylko szkic.");

    public static readonly Failure SourceOfTranslation = Failure.Conflict(CatalogErrorCodes.VersionHasTranslation,
        "Z tego szkicu powstało tłumaczenie, więc nie można go porzucić.");

    public static readonly Failure NotTranslation = Failure.Conflict(CatalogErrorCodes.NotTranslation,
        "Wersja nie jest tłumaczeniem albo język źródłowy nie ma opublikowanej wersji.");

    public static Failure InvalidTransition(VersionState from, VersionState to)
        => Failure.Conflict(CatalogErrorCodes.InvalidTransition,
            $"Przejście ze stanu {EnumText.ToText(from)} do {EnumText.ToText(to)} nie jest dozwolone.");

    public static Failure InvalidDraft(MarkupResult markup, IReadOnlyList<ValidationError> broken)
        => Failure.Validation(
        [
            .. markup.Errors.Select(e => ValidationError.ForLine(e.Line, e.Code, e.Message)),
            .. broken.Where(e => e.Line is not null).OrderBy(e => e.Line),
            .. broken.Where(e => e.Line is null),
        ]);

    public static Failure InvalidBody(IReadOnlyList<MarkupError> errors)
        => Failure.Conflict(CatalogErrorCodes.InvalidBody, "Treść wersji nie jest poprawna.",
            [.. errors.Select(e => new ValidationError(e.Code, e.Message, e.Line))]);

    public static Failure BrokenReferences(IReadOnlyList<ValidationError> brokenReferences)
        => Failure.Conflict(CatalogErrorCodes.BrokenReference, "Wersja wskazuje kody, które już nie istnieją.", brokenReferences);

    public static Failure OpenVersionExists(string parent, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.OpenVersionExists, $"{parent} ma już otwartą wersję w języku '{language}'.");
}
