namespace Materials.Catalog.Domain.Courses;

/// <summary>Tag wersji kursu (kod ze słownika tagów w języku wersji).</summary>
public sealed class CourseTag
{
    private CourseTag()
    {
        Code = string.Empty;
    }

    internal CourseTag(string code) => Code = code;

    public string Code { get; private set; }
}
