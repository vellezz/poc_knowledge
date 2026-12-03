using Materials.Domain.Common;

namespace Materials.Domain.Markup;

public sealed record MarkupReference(ReferenceKind Kind, string? Code, Guid? ExternalId, int Line)
{
    public static MarkupReference ToCode(ReferenceKind kind, string code, int line) => new(kind, code, null, line);

    public static MarkupReference ToExternal(ReferenceKind kind, Guid externalId, int line) => new(kind, null, externalId, line);
}
