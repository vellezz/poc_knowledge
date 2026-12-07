using Materials.Domain.Common;
using Materials.Domain.Markup;

namespace Materials.Domain.CourseVersions;

// What the body of a course version names: an external element by its identifier or a content or term by its code.
public sealed class CourseReference
{
    private CourseReference()
    {
    }

    private CourseReference(ReferenceKind kind, Guid? externalId, string? code)
    {
        Kind = kind;
        ExternalId = externalId;
        Code = code;
    }

    public ReferenceKind Kind { get; private set; }

    public Guid? ExternalId { get; private set; }

    public string? Code { get; private set; }

    internal static CourseReference From(MarkupReference reference) => new(reference.Kind, reference.ExternalId, reference.Code);

    internal CourseReference Copy() => new(Kind, ExternalId, Code);
}
