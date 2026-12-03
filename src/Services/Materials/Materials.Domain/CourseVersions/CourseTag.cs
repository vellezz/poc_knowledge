using Materials.Domain.Codes;

namespace Materials.Domain.CourseVersions;

public sealed class CourseTag
{
    private CourseTag()
    {
    }

    internal CourseTag(DictionaryCode code) => Code = code;

    public DictionaryCode Code { get; private set; }
}
