using System.Linq.Expressions;
using Materials.Application.Common;
using Materials.Domain.BuildingBlocks;
using Materials.Domain.Common;
using Materials.Domain.ContentVersions;
using Materials.Domain.CourseVersions;

namespace Materials.Application.Features.Reading;

public sealed record ReferenceTarget(ReferenceKind? Kind, Guid? ExternalId, string? Code)
{
    public const string MediaKind = "media";
    private const int MaxTextCodeLength = 200;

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
        if (referenceKind is ReferenceKind.Content)
        {
            return Guid.TryParseExact(code, "D", out var contentId)
                ? new ReferenceTarget(referenceKind, contentId, null)
                : Failure.BadRequest(CatalogErrorCodes.InvalidCode, $"Kod '{code}' nie jest identyfikatorem materiału (GUID).");
        }

        if (referenceKind is ReferenceKind.Term)
        {
            return code.Length > MaxTextCodeLength
                ? Failure.BadRequest(CatalogErrors.InvalidParameter, $"Parametr code może mieć najwyżej {MaxTextCodeLength} znaków.")
                : new ReferenceTarget(referenceKind, null, code);
        }

        return Domain.Markup.ExternalId.TryParse(code, out var id)
            ? new ReferenceTarget(referenceKind, id, null)
            : Failure.BadRequest(CatalogErrorCodes.InvalidCode, $"Kod '{code}' nie jest identyfikatorem base62 ({Domain.Markup.ExternalId.Length} znaki).");
    }

    public Expression<Func<VersionReference, bool>> Matches()
    {
        var kind = Kind!.Value;
        if (ExternalId is { } id) return r => r.Kind == kind && r.ExternalId == id;
        var code = Code;
        return r => r.Kind == kind && r.Code == code;
    }

    public Expression<Func<CourseReference, bool>> MatchesInCourse()
    {
        var kind = Kind!.Value;
        if (ExternalId is { } id) return r => r.Kind == kind && r.ExternalId == id;
        var code = Code;
        return r => r.Kind == kind && r.Code == code;
    }
}
