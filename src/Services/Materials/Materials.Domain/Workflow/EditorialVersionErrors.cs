using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Workflow;

public static class EditorialVersionErrors
{
    public static readonly Failure WriteRequired = Failure.Forbidden("Operacja wymaga uprawnienia write.");

    public static readonly Failure ReviewRequired = Failure.Forbidden("Operacja wymaga uprawnienia review.");

    public static readonly Failure PublishRequired = Failure.Forbidden("Operacja wymaga uprawnienia publish.");

    public static readonly Failure DeleteRequired = Failure.Forbidden("Usunięcie wymaga uprawnienia delete.");

    public static readonly Failure CommentRequired =
        Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.Required, "Odrzucenie wymaga komentarza."));

    public static Failure CommentTooLong(int maxLength)
        => Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.TooLong, $"Komentarz może mieć najwyżej {maxLength} znaków."));

    public static readonly Failure ExperienceRequired =
        Failure.Conflict(CatalogErrorCodes.ExperienceRequired, "Publikacja wymaga co najmniej jednego experience.");

    public static readonly Failure UnknownTargetState = Failure.Validation(
        ValidationError.ForField("to", CatalogErrorCodes.InvalidValue, "Stan docelowy to draft, in_review, approved, published albo withdrawn."));

    public static Failure NotFound(Guid versionId) => Failure.NotFound($"Wersja {versionId} nie istnieje.");

    public static readonly Failure NotEditable = Failure.Conflict(CatalogErrorCodes.VersionNotEditable, "Edytować można tylko szkic.");

    public static Failure InvalidTransition(VersionState from, VersionState to)
        => Failure.Conflict(CatalogErrorCodes.InvalidTransition,
            $"Przejście ze stanu {EnumText.ToText(from)} do {EnumText.ToText(to)} nie jest dozwolone.");

    public static Failure OpenVersionExists(string parent, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.OpenVersionExists, $"{parent} ma już otwartą wersję w języku '{language}'.");
}
