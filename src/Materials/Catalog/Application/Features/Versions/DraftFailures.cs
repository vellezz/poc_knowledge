using Materials.Catalog.Application.Common;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Features.Versions;

/// <summary>Porażki tworzenia i zapisu szkiców (materiałów i kursów), wspólne dla obu przypadków użycia.</summary>
internal static class DraftFailures
{
    public static Failure VersionNotFound(Guid versionId) => Failure.NotFound($"Wersja {versionId} nie istnieje.");

    public static Failure ConcurrencyConflict()
        => Failure.Conflict(CatalogErrors.ConcurrencyConflict, "Wersję zmienił w międzyczasie ktoś inny. Odśwież ją i zapisz ponownie.");
}
