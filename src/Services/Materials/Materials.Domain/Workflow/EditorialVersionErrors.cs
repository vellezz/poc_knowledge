using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;

namespace Materials.Domain.Workflow;

/// <summary>Porażki obiegu redakcyjnego wspólne dla wersji materiałów i kursów.</summary>
public static class EditorialVersionErrors
{
    public static readonly Failure WriteRequired = Failure.Forbidden("Operacja wymaga uprawnienia write.");

    public static readonly Failure ReviewRequired = Failure.Forbidden("Operacja wymaga uprawnienia review.");

    public static readonly Failure PublishRequired = Failure.Forbidden("Operacja wymaga uprawnienia publish.");

    public static readonly Failure DeleteRequired = Failure.Forbidden("Usunięcie wymaga uprawnienia delete.");

    /// <summary>Odrzucenie wraca do autora z uwagą recenzji, więc bez komentarza nie ma sensu.</summary>
    public static readonly Failure CommentRequired =
        Failure.Validation(ValidationError.ForField("comment", CatalogErrorCodes.Required, "Odrzucenie wymaga komentarza."));

    public static readonly Failure NotEditable = Failure.Conflict(CatalogErrorCodes.VersionNotEditable, "Edytować można tylko szkic.");

    /// <summary><c>If-Match</c> klienta nie odpowiada bieżącej wersji wiersza: ktoś zapisał szkic w międzyczasie.</summary>
    public static readonly Failure StaleDraft =
        Failure.Conflict(CatalogErrorCodes.ConcurrencyConflict, "Wersję zmienił w międzyczasie ktoś inny. Odśwież ją i zapisz ponownie.");

    /// <summary>Operacja obiegu niedozwolona w bieżącym stanie wersji (stan <c>withdrawn</c> jest końcowy).</summary>
    public static Failure InvalidTransition(VersionState from, VersionState to)
        => Failure.Conflict(CatalogErrorCodes.InvalidTransition,
            $"Przejście ze stanu {EnumText.ToText(from)} do {EnumText.ToText(to)} nie jest dozwolone.");

    /// <summary>W linii języka może być najwyżej jedna otwarta wersja (szkic, w recenzji, zatwierdzona).</summary>
    public static Failure OpenVersionExists(string parent, LanguageCode language)
        => Failure.Conflict(CatalogErrorCodes.OpenVersionExists, $"{parent} ma już otwartą wersję w języku '{language}'.");
}
