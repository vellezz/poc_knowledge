using System.Linq.Expressions;
using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Infrastructure.Persistence.Read.Models;

namespace Materials.Infrastructure.Features.Reading;

/// <summary>
/// Cel zapytania „kto wskazuje kod” — wspólny dla czytelnika (<c>/v1/catalog/references</c>) i panelu
/// (<c>/v1/editorial/where-used</c>): rodzaj i GUID (rodzaje zewnętrzne i media, base62 — D19) albo kod tekstowy
/// (<c>content|term</c>). <see cref="Kind"/> = <c>null</c> to medium.
/// </summary>
internal sealed record ReferenceTarget(ReferenceKind? Kind, Guid? ExternalId, string? Code)
{
    public const string MediaKind = "media";
    private const int MaxTextCodeLength = 200;

    /// <summary>Rodzaj i kod z parametrów zapytania; <paramref name="allowMedia"/> dopuszcza rodzaj <c>media</c> (tylko panel).</summary>
    public static Result<ReferenceTarget> Parse(string? kind, string? code, bool allowMedia)
    {
        var isMedia = allowMedia && kind == MediaKind;
        if (!isMedia && !EnumText.TryParse<ReferenceKind>(kind, out _))
        {
            return Failure.BadRequest(CatalogErrors.InvalidParameter,
                allowMedia ? "Parametr kind to quiz, exercise, test, tool, content, term albo media." : "Parametr kind to quiz, exercise, test, tool, content albo term.");
        }

        if (string.IsNullOrEmpty(code)) return Failure.BadRequest(CatalogErrors.InvalidParameter, "Parametr code jest wymagany.");
        ReferenceKind? referenceKind = isMedia ? null : EnumText.Parse<ReferenceKind>(kind!);
        if (referenceKind is ReferenceKind.Content or ReferenceKind.Term)
        {
            return code.Length > MaxTextCodeLength
                ? Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr code może mieć najwyżej {MaxTextCodeLength} znaków.")
                : new ReferenceTarget(referenceKind, null, code);
        }

        return Domain.Markup.ExternalId.TryParse(code, out var id)
            ? new ReferenceTarget(referenceKind, id, null)
            : Failure.BadRequest(CatalogErrors.InvalidCode, $"Kod '{code}' nie jest identyfikatorem base62 ({Domain.Markup.ExternalId.Length} znaki).");
    }

    /// <summary>Wiersz spisu odwołań wskazujący cel (rodzaj odwołania, nie medium).</summary>
    public Expression<Func<ContentVersionReferenceRow, bool>> Matches()
    {
        var kind = Kind!.Value;
        if (ExternalId is { } id) return r => r.Kind == kind && r.ExternalId == id;
        var code = Code;
        return r => r.Kind == kind && r.Code == code;
    }
}
