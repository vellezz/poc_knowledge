using Materials.Catalog.Application.Common;
using Materials.Catalog.Domain.Common;
using Materials.Catalog.Infrastructure.Persistence.ReadModel;
using Materials.Shared.Domain;

namespace Materials.Catalog.Application.Workflow;

/// <summary>Stan docelowy przejścia z żądania (tekst) — wspólny dla wersji materiałów i kursów.</summary>
internal static class TransitionTarget
{
    public static Result<VersionState> Parse(string? text)
        => EnumText.TryParse<VersionState>(text, out var to)
            ? to
            : Failure.Validation(ValidationError.ForField(
                "to", CatalogErrors.InvalidValue, "Stan docelowy to draft, in_review, approved, published albo withdrawn."));
}
